using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace AuthApp.IntegrationTests;

public sealed class ProfileEndpointTests
{
    [Fact]
    public async Task Get_me_requires_a_bearer_token()
    {
        await using var factory = new ProfileApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/users/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Put_me_requires_a_bearer_token()
    {
        await using var factory = new ProfileApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PutAsJsonAsync(
            "/api/users/me",
            new { name = "Ada Byron Lovelace", email = "ada.byron@example.com" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Get_me_returns_only_the_authenticated_users_profile()
    {
        await using var factory = new ProfileApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await RegisterAndLoginAsync(client);

        var response = await SendAuthorizedAsync(client, HttpMethod.Get, "/api/users/me", accessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadObjectAsync(response);
        Assert.Equal(new[] { "email", "id", "name" }, body.Select(pair => pair.Key).OrderBy(key => key));
        Assert.Equal("Ada Lovelace", body["name"]?.GetValue<string>());
        Assert.Equal("ada@example.com", body["email"]?.GetValue<string>());
        Assert.True(Guid.TryParse(body["id"]?.GetValue<string>(), out _));
    }

    [Fact]
    public async Task Put_me_updates_name_and_email_and_returns_the_updated_profile()
    {
        await using var factory = new ProfileApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await RegisterAndLoginAsync(client);

        var response = await SendAuthorizedAsync(
            client,
            HttpMethod.Put,
            "/api/users/me",
            accessToken,
            new { name = "Ada Byron Lovelace", email = "ada.byron@example.com" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadObjectAsync(response);
        Assert.Equal(new[] { "email", "id", "name" }, body.Select(pair => pair.Key).OrderBy(key => key));
        Assert.Equal("Ada Byron Lovelace", body["name"]?.GetValue<string>());
        Assert.Equal("ada.byron@example.com", body["email"]?.GetValue<string>());

        await AssertProfileAsync(client, accessToken, "Ada Byron Lovelace", "ada.byron@example.com");
    }

    [Fact]
    public async Task Put_me_changes_password_when_current_password_is_valid()
    {
        await using var factory = new ProfileApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await RegisterAndLoginAsync(client);

        var response = await SendAuthorizedAsync(
            client,
            HttpMethod.Put,
            "/api/users/me",
            accessToken,
            new
            {
                name = "Ada Lovelace",
                email = "ada@example.com",
                currentPassword = "secret123",
                newPassword = "newsecret123",
                confirmNewPassword = "newsecret123"
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadObjectAsync(response);
        Assert.Equal(new[] { "email", "id", "name" }, body.Select(pair => pair.Key).OrderBy(key => key));
        Assert.Equal("Ada Lovelace", body["name"]?.GetValue<string>());
        Assert.Equal("ada@example.com", body["email"]?.GetValue<string>());

        var newPasswordLogin = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { email = "ada@example.com", password = "newsecret123" });
        Assert.Equal(HttpStatusCode.OK, newPasswordLogin.StatusCode);
    }

    [Fact]
    public async Task Put_me_rejects_an_invalid_current_password_without_updating_the_profile()
    {
        await using var factory = new ProfileApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await RegisterAndLoginAsync(client);

        var response = await SendAuthorizedAsync(
            client,
            HttpMethod.Put,
            "/api/users/me",
            accessToken,
            new
            {
                name = "Ada Byron Lovelace",
                email = "ada.byron@example.com",
                currentPassword = "wrong-password",
                newPassword = "newsecret123",
                confirmNewPassword = "newsecret123"
            });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var body = await ReadObjectAsync(response);
        Assert.Equal("invalid_credentials", body["code"]?.GetValue<string>());

        await AssertProfileAsync(client, accessToken, "Ada Lovelace", "ada@example.com");
    }

    [Fact]
    public async Task Put_me_rejects_an_email_owned_by_another_user_without_updating_the_profile()
    {
        await using var factory = new ProfileApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await RegisterAndLoginAsync(client);
        await RegisterUserAsync(client, "Grace Hopper", "grace@example.com", "secret123");

        var response = await SendAuthorizedAsync(
            client,
            HttpMethod.Put,
            "/api/users/me",
            accessToken,
            new { name = "Ada Byron Lovelace", email = "grace@example.com" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await ReadObjectAsync(response);
        Assert.Equal("email_already_registered", body["code"]?.GetValue<string>());

        await AssertProfileAsync(client, accessToken, "Ada Lovelace", "ada@example.com");
    }

    [Theory]
    [InlineData(null, "newsecret123", "newsecret123")]
    [InlineData("secret123", null, "newsecret123")]
    [InlineData("secret123", "newsecret123", null)]
    public async Task Put_me_rejects_partial_password_fields_without_updating_the_profile(
        string? currentPassword,
        string? newPassword,
        string? confirmNewPassword)
    {
        await using var factory = new ProfileApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await RegisterAndLoginAsync(client);

        var response = await SendAuthorizedAsync(
            client,
            HttpMethod.Put,
            "/api/users/me",
            accessToken,
            new
            {
                name = "Ada Byron Lovelace",
                email = "ada.byron@example.com",
                currentPassword,
                newPassword,
                confirmNewPassword
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadObjectAsync(response);
        Assert.Equal("validation_error", body["code"]?.GetValue<string>());

        await AssertProfileAsync(client, accessToken, "Ada Lovelace", "ada@example.com");
    }

    [Fact]
    public async Task Put_me_treats_null_required_fields_as_validation_errors()
    {
        await using var factory = new ProfileApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await RegisterAndLoginAsync(client);

        var response = await SendAuthorizedAsync(
            client,
            HttpMethod.Put,
            "/api/users/me",
            accessToken,
            new { name = (string?)null, email = (string?)null });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadObjectAsync(response);
        Assert.Equal("validation_error", body["code"]?.GetValue<string>());
        var errors = body["errors"]!.AsObject();
        Assert.Contains("name", errors.Select(pair => pair.Key));
        Assert.Contains("email", errors.Select(pair => pair.Key));

        await AssertProfileAsync(client, accessToken, "Ada Lovelace", "ada@example.com");
    }

    private static async Task<string> RegisterAndLoginAsync(HttpClient client)
    {
        await RegisterUserAsync(client, "Ada Lovelace", "ada@example.com", "secret123");

        var loginResponse = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { email = "ada@example.com", password = "secret123" });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var loginBody = await ReadObjectAsync(loginResponse);
        return loginBody["accessToken"]!.GetValue<string>();
    }

    private static async Task RegisterUserAsync(HttpClient client, string name, string email, string password)
    {
        var response = await client.PostAsJsonAsync(
            "/api/auth/register",
            new { name, email, password, confirmPassword = password });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private static async Task<HttpResponseMessage> SendAuthorizedAsync(
        HttpClient client,
        HttpMethod method,
        string url,
        string accessToken,
        object? body = null)
    {
        using var request = new HttpRequestMessage(method, url)
        {
            Content = body is null ? null : JsonContent.Create(body)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        return await client.SendAsync(request);
    }

    private static async Task AssertProfileAsync(HttpClient client, string accessToken, string name, string email)
    {
        var response = await SendAuthorizedAsync(client, HttpMethod.Get, "/api/users/me", accessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadObjectAsync(response);
        Assert.Equal(name, body["name"]?.GetValue<string>());
        Assert.Equal(email, body["email"]?.GetValue<string>());
    }

    private static async Task<JsonObject> ReadObjectAsync(HttpResponseMessage response) =>
        JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject();

    private sealed class ProfileApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        private readonly string _connectionString;

        public ProfileApiFactory()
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
