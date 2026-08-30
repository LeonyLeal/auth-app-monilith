using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace AuthApp.IntegrationTests;

public sealed class HealthEndpointTests
{
    [Fact]
    public async Task Get_health_returns_ok_status()
    {
        await using var factory = new HealthApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<HealthResponse>();

        Assert.NotNull(body);
        Assert.Equal("ok", body.Status);
    }

    private sealed record HealthResponse(string Status);

    private sealed class HealthApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _databasePath = Path.Combine(
            Path.GetTempPath(),
            $"{Guid.NewGuid():N}.db");
        private readonly string _connectionString;

        public HealthApiFactory()
        {
            _connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Pooling = false
            }.ToString();
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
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
