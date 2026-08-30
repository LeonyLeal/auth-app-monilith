using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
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
