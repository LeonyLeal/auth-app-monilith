using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace AuthApp.IntegrationTests;

public sealed class LoginEndpointTests
{
    [Fact]
    public async Task Post_login_returns_minimal_auth_response_and_http_only_refresh_cookie()
    {
        await using var factory = new LoginApiFactory();
        using var client = factory.CreateClient();
        await RegisterUserAsync(client);

        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { email = "ada@example.com", password = "secret123" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject();
        Assert.Equal(new[] { "accessToken", "expiresAtUtc", "user" }, body.Select(pair => pair.Key).OrderBy(key => key));
        Assert.False(string.IsNullOrWhiteSpace(body["accessToken"]?.GetValue<string>()));
        Assert.True(DateTime.TryParse(body["expiresAtUtc"]?.GetValue<string>(), out _));

        var user = body["user"]!.AsObject();
        Assert.Equal(new[] { "email", "id", "name" }, user.Select(pair => pair.Key).OrderBy(key => key));
        Assert.Equal("Ada Lovelace", user["name"]?.GetValue<string>());
        Assert.Equal("ada@example.com", user["email"]?.GetValue<string>());
        Assert.False(body.ContainsKey("password"));
        Assert.False(body.ContainsKey("passwordHash"));
        Assert.False(body.ContainsKey("refreshToken"));
        Assert.False(body.ContainsKey("normalizedEmail"));

        var refreshCookie = GetRefreshCookie(response);
        Assert.Contains("HttpOnly", refreshCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("SameSite=Strict", refreshCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Path=/", refreshCookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Post_login_with_invalid_credentials_returns_generic_unauthorized_problem()
    {
        await using var factory = new LoginApiFactory();
        using var client = factory.CreateClient();
        await RegisterUserAsync(client);

        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { email = "ada@example.com", password = "not-the-password" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject();
        Assert.Equal("invalid_credentials", body["code"]?.GetValue<string>());
        Assert.False(body.ContainsKey("password"));
        Assert.False(body.ContainsKey("passwordHash"));
        Assert.False(body.ContainsKey("refreshToken"));
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    private static async Task RegisterUserAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                name = "Ada Lovelace",
                email = "ada@example.com",
                password = "secret123",
                confirmPassword = "secret123"
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private static string GetRefreshCookie(HttpResponseMessage response)
    {
        Assert.True(response.Headers.TryGetValues("Set-Cookie", out var values));
        return Assert.Single(values.Where(value => value.StartsWith("auth_refresh=", StringComparison.OrdinalIgnoreCase)));
    }

    private sealed class LoginApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        private readonly string _connectionString;

        public LoginApiFactory()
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
