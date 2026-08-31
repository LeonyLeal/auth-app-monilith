using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using AuthApp.Api.Authentication;
using AuthApp.Infrastructure.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AuthApp.IntegrationTests;

public sealed class AuthenticationEndpointTests
{
    [Fact]
    public async Task Get_me_requires_a_bearer_token()
    {
        await using var factory = new AuthenticationApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Post_refresh_with_mismatched_origin_is_rejected_without_rotating_the_session()
    {
        await using var factory = new AuthenticationApiFactory();
        using var client = factory.CreateClient();
        await RegisterUserAsync(client);

        var loginResponse = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { email = "ada@example.com", password = "secret123" });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        using var invalidOriginRequest = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        invalidOriginRequest.Headers.Add("Cookie", ToCookieHeader(GetRefreshCookie(loginResponse)));
        invalidOriginRequest.Headers.Add("Origin", "https://other.example");

        var invalidOriginResponse = await client.SendAsync(invalidOriginRequest);
        Assert.Equal(HttpStatusCode.Forbidden, invalidOriginResponse.StatusCode);
        var invalidOriginBody = JsonNode.Parse(await invalidOriginResponse.Content.ReadAsStringAsync())!.AsObject();
        Assert.Equal("invalid_origin", invalidOriginBody["code"]?.GetValue<string>());

        using var matchingOriginRequest = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        matchingOriginRequest.Headers.Add("Cookie", ToCookieHeader(GetRefreshCookie(loginResponse)));
        matchingOriginRequest.Headers.Add("Origin", GetOrigin(client));

        var matchingOriginResponse = await client.SendAsync(matchingOriginRequest);
        Assert.Equal(HttpStatusCode.OK, matchingOriginResponse.StatusCode);
    }

    [Fact]
    public async Task Post_refresh_with_a_malformed_origin_is_rejected_without_rotating_the_session()
    {
        await using var factory = new AuthenticationApiFactory();
        using var client = factory.CreateClient();
        await RegisterUserAsync(client);

        var loginResponse = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { email = "ada@example.com", password = "secret123" });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        using var invalidOriginRequest = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        invalidOriginRequest.Headers.Add("Cookie", ToCookieHeader(GetRefreshCookie(loginResponse)));
        invalidOriginRequest.Headers.Add("Origin", "not an origin");

        var invalidOriginResponse = await client.SendAsync(invalidOriginRequest);
        Assert.Equal(HttpStatusCode.Forbidden, invalidOriginResponse.StatusCode);
        var invalidOriginBody = JsonNode.Parse(await invalidOriginResponse.Content.ReadAsStringAsync())!.AsObject();
        Assert.Equal("invalid_origin", invalidOriginBody["code"]?.GetValue<string>());

        using var matchingOriginRequest = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        matchingOriginRequest.Headers.Add("Cookie", ToCookieHeader(GetRefreshCookie(loginResponse)));
        matchingOriginRequest.Headers.Add("Origin", GetOrigin(client));

        var matchingOriginResponse = await client.SendAsync(matchingOriginRequest);
        Assert.Equal(HttpStatusCode.OK, matchingOriginResponse.StatusCode);
    }

    [Fact]
    public async Task Post_logout_with_mismatched_origin_is_rejected_without_revoking_the_session()
    {
        await using var factory = new AuthenticationApiFactory();
        using var client = factory.CreateClient();
        await RegisterUserAsync(client);

        var loginResponse = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { email = "ada@example.com", password = "secret123" });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        using var invalidOriginRequest = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        invalidOriginRequest.Headers.Add("Cookie", ToCookieHeader(GetRefreshCookie(loginResponse)));
        invalidOriginRequest.Headers.Add("Origin", "https://other.example");

        var invalidOriginResponse = await client.SendAsync(invalidOriginRequest);
        Assert.Equal(HttpStatusCode.Forbidden, invalidOriginResponse.StatusCode);
        var invalidOriginBody = JsonNode.Parse(await invalidOriginResponse.Content.ReadAsStringAsync())!.AsObject();
        Assert.Equal("invalid_origin", invalidOriginBody["code"]?.GetValue<string>());

        using var matchingOriginRequest = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        matchingOriginRequest.Headers.Add("Cookie", ToCookieHeader(GetRefreshCookie(loginResponse)));
        matchingOriginRequest.Headers.Add("Origin", GetOrigin(client));

        var matchingOriginResponse = await client.SendAsync(matchingOriginRequest);
        Assert.Equal(HttpStatusCode.OK, matchingOriginResponse.StatusCode);
    }

    [Fact]
    public void Jwt_configuration_accepts_the_public_placeholder_only_in_development()
    {
        var options = new JwtOptions
        {
            Issuer = "test-issuer",
            Audience = "test-audience",
            SigningKey = JwtOptions.DevelopmentPlaceholderSigningKey,
            ExpirationMinutes = 10,
            RefreshExpirationDays = 30
        };

        Assert.True(JwtOptions.IsValid(options, isDevelopment: true, out _));
        Assert.False(JwtOptions.IsValid(options, isDevelopment: false, out _));
    }

    [Fact]
    public void Refresh_cookie_is_secure_outside_development_only()
    {
        var expiration = DateTime.UtcNow.AddDays(1);
        var developmentCookie = new RefreshCookieOptions(new TestHostEnvironment(Environments.Development)).Create(expiration);
        var productionCookie = new RefreshCookieOptions(new TestHostEnvironment(Environments.Production)).Create(expiration);

        Assert.False(developmentCookie.Secure);
        Assert.True(productionCookie.Secure);
    }

    [Fact]
    public void Production_startup_rejects_the_public_development_signing_key()
    {
        using var factory = new ProductionPlaceholderApiFactory();

        Assert.ThrowsAny<Exception>(() => factory.CreateClient());
    }

    [Fact]
    public async Task Authenticated_user_can_refresh_and_read_their_minimal_profile()
    {
        await using var factory = new AuthenticationApiFactory();
        using var client = factory.CreateClient();
        await RegisterUserAsync(client);

        var loginResponse = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { email = "ada@example.com", password = "secret123" });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var loginBody = JsonNode.Parse(await loginResponse.Content.ReadAsStringAsync())!.AsObject();
        var refreshRequest = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        refreshRequest.Headers.Add("Cookie", ToCookieHeader(GetRefreshCookie(loginResponse)));
        refreshRequest.Headers.Add("Origin", GetOrigin(client));

        var refreshResponse = await client.SendAsync(refreshRequest);
        Assert.Equal(HttpStatusCode.OK, refreshResponse.StatusCode);

        var refreshBody = JsonNode.Parse(await refreshResponse.Content.ReadAsStringAsync())!.AsObject();
        Assert.Equal(new[] { "accessToken", "expiresAtUtc", "user" }, refreshBody.Select(pair => pair.Key).OrderBy(key => key));
        Assert.False(refreshBody.ContainsKey("refreshToken"));
        Assert.False(refreshBody.ContainsKey("password"));
        Assert.False(refreshBody.ContainsKey("passwordHash"));
        Assert.False(refreshBody.ContainsKey("normalizedEmail"));
        Assert.Contains("HttpOnly", GetRefreshCookie(refreshResponse), StringComparison.OrdinalIgnoreCase);

        using var meRequest = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        meRequest.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            refreshBody["accessToken"]!.GetValue<string>());

        var meResponse = await client.SendAsync(meRequest);
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);

        var meBody = JsonNode.Parse(await meResponse.Content.ReadAsStringAsync())!.AsObject();
        Assert.Equal(new[] { "email", "id", "name" }, meBody.Select(pair => pair.Key).OrderBy(key => key));
        Assert.Equal(loginBody["user"]!["id"]!.GetValue<string>(), meBody["id"]?.GetValue<string>());
        Assert.Equal("Ada Lovelace", meBody["name"]?.GetValue<string>());
        Assert.Equal("ada@example.com", meBody["email"]?.GetValue<string>());
    }

    [Fact]
    public async Task Post_logout_revokes_refresh_session_and_succeeds_without_cookie()
    {
        await using var factory = new AuthenticationApiFactory();
        using var client = factory.CreateClient();
        await RegisterUserAsync(client);

        var loginResponse = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { email = "ada@example.com", password = "secret123" });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var logoutRequest = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        logoutRequest.Headers.Add("Cookie", ToCookieHeader(GetRefreshCookie(loginResponse)));
        logoutRequest.Headers.Add("Origin", GetOrigin(client));
        var logoutResponse = await client.SendAsync(logoutRequest);

        Assert.Equal(HttpStatusCode.NoContent, logoutResponse.StatusCode);
        Assert.Contains("expires=Thu, 01 Jan 1970", GetRefreshCookie(logoutResponse), StringComparison.OrdinalIgnoreCase);

        var replayRequest = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        replayRequest.Headers.Add("Cookie", ToCookieHeader(GetRefreshCookie(loginResponse)));
        var replayResponse = await client.SendAsync(replayRequest);
        Assert.Equal(HttpStatusCode.Unauthorized, replayResponse.StatusCode);

        var replayBody = JsonNode.Parse(await replayResponse.Content.ReadAsStringAsync())!.AsObject();
        Assert.Equal("invalid_session", replayBody["code"]?.GetValue<string>());

        var missingCookieResponse = await client.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, missingCookieResponse.StatusCode);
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

    private static string ToCookieHeader(string setCookieHeader) => setCookieHeader.Split(';', 2)[0];

    private static string GetOrigin(HttpClient client) =>
        client.BaseAddress!.GetLeftPart(UriPartial.Authority);

    private sealed class AuthenticationApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        private readonly string _connectionString;

        public AuthenticationApiFactory()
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

    private sealed class ProductionPlaceholderApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        private readonly string _connectionString;

        public ProductionPlaceholderApiFactory()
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
            builder.UseSetting(WebHostDefaults.EnvironmentKey, Environments.Production);
            builder.UseSetting("ConnectionStrings:Default", _connectionString);
            builder.UseSetting("Jwt:Issuer", "test-issuer");
            builder.UseSetting("Jwt:Audience", "test-audience");
            builder.UseSetting("Jwt:SigningKey", JwtOptions.DevelopmentPlaceholderSigningKey);
            builder.UseSetting("Jwt:ExpirationMinutes", "10");
            builder.UseSetting("Jwt:RefreshExpirationDays", "30");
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
