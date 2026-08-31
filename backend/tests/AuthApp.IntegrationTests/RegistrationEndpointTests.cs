using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using AuthApp.Application.Common.Errors;
using AuthApp.Domain.Users;
using AuthApp.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AuthApp.IntegrationTests;

public sealed class RegistrationEndpointTests
{
    [Fact]
    public async Task Post_register_returns_created_payload_and_rejects_duplicate_email()
    {
        await using var factory = new RegistrationApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", CreateValidRequest());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())?.AsObject();

        Assert.NotNull(body);
        Assert.True(body.TryGetPropertyValue("id", out var idNode));
        Assert.True(Guid.TryParse(idNode?.GetValue<string>(), out _));
        Assert.Equal("Ada Lovelace", body["name"]?.GetValue<string>());
        Assert.Equal("ada@example.com", body["email"]?.GetValue<string>());
        Assert.False(body.ContainsKey("password"));
        Assert.False(body.ContainsKey("passwordHash"));
        Assert.False(body.ContainsKey("normalizedEmail"));

        var duplicateResponse = await client.PostAsJsonAsync("/api/auth/register", CreateValidRequest());

        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);

        var duplicateBody = JsonNode.Parse(await duplicateResponse.Content.ReadAsStringAsync())?.AsObject();

        Assert.NotNull(duplicateBody);
        Assert.Equal("email_already_registered", duplicateBody["code"]?.GetValue<string>());
        Assert.Equal("https://httpstatuses.com/409", duplicateBody["type"]?.GetValue<string>());
        Assert.Equal("Email is already registered", duplicateBody["title"]?.GetValue<string>());
        Assert.Equal(409, duplicateBody["status"]?.GetValue<int>());
        Assert.False(string.IsNullOrWhiteSpace(duplicateBody["traceId"]?.GetValue<string>()));
    }

    [Fact]
    public async Task Post_register_returns_validation_error_with_all_invalid_fields()
    {
        await using var factory = new RegistrationApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                name = " ",
                email = "not-an-email",
                password = "123",
                confirmPassword = "456"
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())?.AsObject();

        Assert.NotNull(body);
        Assert.Equal("validation_error", body["code"]?.GetValue<string>());

        var errors = body["errors"]?.AsObject();

        Assert.NotNull(errors);
        Assert.Contains("name", errors.Select(pair => pair.Key));
        Assert.Contains("email", errors.Select(pair => pair.Key));
        Assert.Contains("password", errors.Select(pair => pair.Key));
        Assert.Contains("confirmPassword", errors.Select(pair => pair.Key));
    }

    [Fact]
    public async Task Post_register_missing_fields_returns_stable_validation_problem()
    {
        await using var factory = new RegistrationApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject();

        Assert.Equal(
            new[] { "code", "errors", "status", "title", "traceId", "type" },
            body.Select(pair => pair.Key).OrderBy(key => key).ToArray());
        Assert.Equal("https://httpstatuses.com/400", body["type"]?.GetValue<string>());
        Assert.Equal("Validation failed", body["title"]?.GetValue<string>());
        Assert.Equal(400, body["status"]?.GetValue<int>());
        Assert.Equal("validation_error", body["code"]?.GetValue<string>());
        Assert.False(string.IsNullOrWhiteSpace(body["traceId"]?.GetValue<string>()));

        var errors = body["errors"]!.AsObject();
        Assert.Equal(
            new[] { "confirmPassword", "email", "name", "password" },
            errors.Select(pair => pair.Key).OrderBy(key => key).ToArray());
    }

    [Fact]
    public async Task Post_register_null_fields_returns_stable_validation_problem()
    {
        await using var factory = new RegistrationApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                name = (string?)null,
                email = (string?)null,
                password = (string?)null,
                confirmPassword = (string?)null
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject();

        Assert.Equal("validation_error", body["code"]?.GetValue<string>());
        Assert.Equal("https://httpstatuses.com/400", body["type"]?.GetValue<string>());
        Assert.Equal("Validation failed", body["title"]?.GetValue<string>());
        Assert.Equal(400, body["status"]?.GetValue<int>());
        Assert.False(string.IsNullOrWhiteSpace(body["traceId"]?.GetValue<string>()));

        var errors = body["errors"]!.AsObject();
        Assert.Equal(
            new[] { "confirmPassword", "email", "name", "password" },
            errors.Select(pair => pair.Key).OrderBy(key => key).ToArray());
    }

    [Fact]
    public async Task Post_register_treats_email_lookup_as_case_insensitive()
    {
        await using var factory = new RegistrationApiFactory();
        using var client = factory.CreateClient();

        var firstResponse = await client.PostAsJsonAsync("/api/auth/register", CreateValidRequest());

        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);

        var duplicateResponse = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                name = "Ada Lovelace",
                email = "ADA@EXAMPLE.COM",
                password = "secret123",
                confirmPassword = "secret123"
            });

        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);

        var body = JsonNode.Parse(await duplicateResponse.Content.ReadAsStringAsync())?.AsObject();

        Assert.NotNull(body);
        Assert.Equal("email_already_registered", body["code"]?.GetValue<string>());
        Assert.Equal("https://httpstatuses.com/409", body["type"]?.GetValue<string>());
        Assert.Equal("Email is already registered", body["title"]?.GetValue<string>());
        Assert.Equal(409, body["status"]?.GetValue<int>());
        Assert.False(string.IsNullOrWhiteSpace(body["traceId"]?.GetValue<string>()));
    }

    [Fact]
    public async Task Sqlite_migration_creates_users_table_and_unique_normalized_email_index()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AuthDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var dbContext = new AuthDbContext(options);
        await dbContext.Database.MigrateAsync();

        await using var tableCommand = connection.CreateCommand();
        tableCommand.CommandText =
            "SELECT sql FROM sqlite_master WHERE type = 'table' AND name = 'Users'";
        var tableSql = (string?)await tableCommand.ExecuteScalarAsync();

        await using var indexCommand = connection.CreateCommand();
        indexCommand.CommandText =
            "SELECT sql FROM sqlite_master WHERE type = 'index' AND name = 'IX_Users_NormalizedEmail'";
        var indexSql = (string?)await indexCommand.ExecuteScalarAsync();

        Assert.Contains("NormalizedEmail", tableSql);
        Assert.Contains("UNIQUE", indexSql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Sqlite_user_repository_translates_normalized_email_unique_conflict()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AuthDbContext>()
            .UseSqlite(connection)
            .Options;

        await using (var migrationContext = new AuthDbContext(options))
        {
            await migrationContext.Database.MigrateAsync();
        }

        await using (var firstContext = new AuthDbContext(options))
        {
            var repository = new SqliteUserRepository(firstContext);
            await repository.AddAsync(
                User.Create("Ada Lovelace", "ada@example.com", "ADA@EXAMPLE.COM", "hash-1"),
                CancellationToken.None);
        }

        await using var secondContext = new AuthDbContext(options);
        var secondRepository = new SqliteUserRepository(secondContext);

        var error = await Assert.ThrowsAsync<ConflictException>(() =>
            secondRepository.AddAsync(
                User.Create("Another Ada", "ADA@example.com", "ADA@EXAMPLE.COM", "hash-2"),
                CancellationToken.None));

        Assert.Equal("email_already_registered", error.Code);
        Assert.Equal("Email is already registered.", error.Message);
    }

    private static object CreateValidRequest() =>
        new
        {
            name = "Ada Lovelace",
            email = "ada@example.com",
            password = "secret123",
            confirmPassword = "secret123"
        };

    private sealed class RegistrationApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _databasePath = Path.Combine(
            Path.GetTempPath(),
            $"{Guid.NewGuid():N}.db");
        private readonly string _connectionString;

        public RegistrationApiFactory()
        {
            _connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Pooling = false
            }.ToString();
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.UseSetting("ConnectionStrings:Default", _connectionString);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            DeleteDatabaseFile();
        }

        public override async ValueTask DisposeAsync()
        {
            await base.DisposeAsync();
            DeleteDatabaseFile();
        }

        private void DeleteDatabaseFile()
        {
            if (File.Exists(_databasePath))
            {
                File.Delete(_databasePath);
            }
        }
    }
}
