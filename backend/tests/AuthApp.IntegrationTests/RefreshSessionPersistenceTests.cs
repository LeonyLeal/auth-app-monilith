using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using AuthApp.Application.Common.Errors;
using AuthApp.Domain.Auth;
using AuthApp.Domain.Users;
using AuthApp.Infrastructure;
using AuthApp.Infrastructure.Persistence;
using AuthApp.Infrastructure.Security;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace AuthApp.IntegrationTests;

public sealed class RefreshSessionPersistenceTests
{
    [Theory]
    [InlineData("Jwt:Issuer", "")]
    [InlineData("Jwt:Audience", "")]
    [InlineData("Jwt:SigningKey", "short")]
    [InlineData("Jwt:ExpirationMinutes", "0")]
    [InlineData("Jwt:RefreshExpirationDays", "0")]
    public async Task Jwt_options_reject_invalid_required_settings_at_host_startup(string setting, string value)
    {
        var values = CreateJwtSettings();
        values[setting] = value;
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();
        using var host = new HostBuilder()
            .ConfigureServices(services => services.AddInfrastructure(configuration))
            .Build();

        await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync());
    }

    [Fact]
    public void Jwt_access_token_contains_only_the_approved_claims_and_validates()
    {
        var options = CreateJwtOptions();
        var user = User.Create("Ada Lovelace", "ada@example.com", "ADA@EXAMPLE.COM", "hash");
        var nowUtc = new DateTime(2026, 8, 31, 12, 0, 0, DateTimeKind.Utc);
        var service = new JwtAccessTokenService(Options.Create(options));

        var result = service.Create(user, nowUtc);
        var token = new JwtSecurityTokenHandler().ReadJwtToken(result.Token);
        var validationHandler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var validated = validationHandler.ValidateToken(
            result.Token,
            new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(
                    System.Text.Encoding.UTF8.GetBytes(options.SigningKey)),
                ValidateIssuer = true,
                ValidIssuer = options.Issuer,
                ValidateAudience = true,
                ValidAudience = options.Audience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero
            },
            out _);

        Assert.Equal(nowUtc.AddMinutes(options.ExpirationMinutes), result.ExpiresAtUtc);
        Assert.Equal(
            new[] { "aud", "exp", "iat", "iss", "sub" },
            token.Payload.Keys.OrderBy(key => key).ToArray());
        Assert.Equal(user.Id.ToString(), validated.FindFirst(JwtRegisteredClaimNames.Sub)?.Value);
        Assert.Equal(SecurityAlgorithms.HmacSha256, token.Header.Alg);
    }

    [Fact]
    public async Task Create_persists_only_a_hash_and_schema_includes_refresh_session_indexes()
    {
        await using var fixture = await RefreshStoreFixture.CreateAsync();
        var nowUtc = new DateTime(2026, 8, 31, 12, 0, 0, DateTimeKind.Utc);

        var created = await fixture.Store.CreateAsync(fixture.User.Id, nowUtc, CancellationToken.None);
        var persisted = await fixture.DbContext.RefreshSessions.SingleAsync();

        Assert.NotEqual(created.RawToken, persisted.TokenHash);
        Assert.Matches("^[A-Za-z0-9_-]+$", created.RawToken);
        Assert.True(created.RawToken.Length >= 43);
        Assert.DoesNotContain(
            await fixture.DbContext.RefreshSessions.Select(session => session.TokenHash).ToListAsync(),
            hash => hash == created.RawToken);

        var indexes = new List<string>();
        await using var command = fixture.Connection.CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_master WHERE type = 'index' AND tbl_name = 'RefreshSessions'";
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            indexes.Add(reader.GetString(0));
        }

        Assert.Contains("IX_RefreshSessions_TokenHash", indexes);
        Assert.Contains("IX_RefreshSessions_FamilyId", indexes);
        Assert.Contains("IX_RefreshSessions_UserId", indexes);
    }

    [Fact]
    public async Task Rotate_replaces_an_active_session_and_links_the_old_record()
    {
        await using var fixture = await RefreshStoreFixture.CreateAsync();
        var nowUtc = new DateTime(2026, 8, 31, 12, 0, 0, DateTimeKind.Utc);
        var created = await fixture.Store.CreateAsync(fixture.User.Id, nowUtc, CancellationToken.None);

        var rotation = await fixture.Store.RotateAsync(
            created.RawToken,
            nowUtc.AddMinutes(1),
            CancellationToken.None);
        var sessions = await fixture.DbContext.RefreshSessions
            .OrderBy(session => session.CreatedAtUtc)
            .ToListAsync();

        Assert.NotNull(rotation);
        Assert.NotEqual(created.RawToken, rotation.NewRawToken);
        Assert.Equal(fixture.User.Id, rotation.UserId);
        Assert.Equal(2, sessions.Count);
        Assert.NotNull(sessions[0].RevokedAtUtc);
        Assert.Equal("rotated", sessions[0].RevocationReason);
        Assert.Equal(sessions[1].Id, sessions[0].ReplacedById);
        Assert.Null(sessions[1].RevokedAtUtc);
        Assert.Equal(sessions[0].FamilyId, sessions[1].FamilyId);
    }

    [Fact]
    public async Task Rotate_returns_null_for_unknown_and_expired_tokens()
    {
        await using var fixture = await RefreshStoreFixture.CreateAsync();
        var nowUtc = new DateTime(2026, 8, 31, 12, 0, 0, DateTimeKind.Utc);
        var created = await fixture.Store.CreateAsync(fixture.User.Id, nowUtc, CancellationToken.None);

        var unknown = await fixture.Store.RotateAsync("unknown-token", nowUtc, CancellationToken.None);
        var expired = await fixture.Store.RotateAsync(
            created.RawToken,
            nowUtc.AddDays(fixture.Options.RefreshExpirationDays),
            CancellationToken.None);

        Assert.Null(unknown);
        Assert.Null(expired);
    }

    [Fact]
    public async Task Reuse_revokes_the_entire_family_without_creating_another_replacement()
    {
        await using var fixture = await RefreshStoreFixture.CreateAsync();
        var nowUtc = new DateTime(2026, 8, 31, 12, 0, 0, DateTimeKind.Utc);
        var created = await fixture.Store.CreateAsync(fixture.User.Id, nowUtc, CancellationToken.None);
        var firstRotation = await fixture.Store.RotateAsync(
            created.RawToken,
            nowUtc.AddMinutes(1),
            CancellationToken.None);

        await Assert.ThrowsAsync<RefreshSessionReuseDetectedException>(
            () => fixture.Store.RotateAsync(
                created.RawToken,
                nowUtc.AddMinutes(2),
                CancellationToken.None));
        var sessions = await fixture.DbContext.RefreshSessions.ToListAsync();

        Assert.NotNull(firstRotation);
        Assert.Equal(2, sessions.Count);
        Assert.All(sessions, session => Assert.NotNull(session.RevokedAtUtc));
        Assert.Contains(sessions, session => session.RevocationReason == "reuse_detected");
        await Assert.ThrowsAsync<RefreshSessionReuseDetectedException>(
            () => fixture.Store.RotateAsync(
                firstRotation.NewRawToken,
                nowUtc.AddMinutes(3),
                CancellationToken.None));
    }

    [Fact]
    public async Task Reuse_is_detected_before_expiry_and_revokes_the_active_family_session()
    {
        await using var fixture = await RefreshStoreFixture.CreateAsync();
        var nowUtc = new DateTime(2026, 8, 31, 12, 0, 0, DateTimeKind.Utc);
        var created = await fixture.Store.CreateAsync(fixture.User.Id, nowUtc, CancellationToken.None);
        var rotation = await fixture.Store.RotateAsync(
            created.RawToken,
            nowUtc.AddMinutes(1),
            CancellationToken.None);

        await Assert.ThrowsAsync<RefreshSessionReuseDetectedException>(
            () => fixture.Store.RotateAsync(
                created.RawToken,
                nowUtc.AddDays(fixture.Options.RefreshExpirationDays).AddMinutes(1),
                CancellationToken.None));

        Assert.NotNull(rotation);
        var activeReplacement = await fixture.DbContext.RefreshSessions.SingleAsync(
            session => session.TokenHash == RefreshTokenGenerator.Hash(rotation.NewRawToken));
        Assert.NotNull(activeReplacement.RevokedAtUtc);
        Assert.Equal("reuse_detected", activeReplacement.RevocationReason);
    }

    [Fact]
    public async Task Revoke_and_revoke_family_are_idempotent()
    {
        await using var fixture = await RefreshStoreFixture.CreateAsync();
        var nowUtc = new DateTime(2026, 8, 31, 12, 0, 0, DateTimeKind.Utc);
        var first = await fixture.Store.CreateAsync(fixture.User.Id, nowUtc, CancellationToken.None);
        var second = await fixture.Store.CreateAsync(fixture.User.Id, nowUtc, CancellationToken.None);
        var firstSession = await fixture.DbContext.RefreshSessions
            .SingleAsync(session => session.TokenHash == RefreshTokenGenerator.Hash(first.RawToken));

        await fixture.Store.RevokeAsync("unknown-token", nowUtc, CancellationToken.None);
        await fixture.Store.RevokeAsync(first.RawToken, nowUtc, CancellationToken.None);
        await fixture.Store.RevokeAsync(first.RawToken, nowUtc.AddMinutes(1), CancellationToken.None);
        await fixture.Store.RevokeFamilyAsync(firstSession.FamilyId, nowUtc, CancellationToken.None);
        await fixture.Store.RevokeFamilyAsync(firstSession.FamilyId, nowUtc.AddMinutes(1), CancellationToken.None);

        var firstPersisted = await fixture.DbContext.RefreshSessions
            .SingleAsync(session => session.TokenHash == RefreshTokenGenerator.Hash(first.RawToken));
        var secondPersisted = await fixture.DbContext.RefreshSessions
            .SingleAsync(session => session.TokenHash == RefreshTokenGenerator.Hash(second.RawToken));

        Assert.NotNull(firstPersisted.RevokedAtUtc);
        Assert.Null(secondPersisted.RevokedAtUtc);

        await fixture.Store.RevokeFamilyAsync(secondPersisted.FamilyId, nowUtc, CancellationToken.None);
        await fixture.Store.RevokeFamilyAsync(secondPersisted.FamilyId, nowUtc.AddMinutes(1), CancellationToken.None);

        Assert.All(
            await fixture.DbContext.RefreshSessions.ToListAsync(),
            session => Assert.NotNull(session.RevokedAtUtc));
    }

    private static Dictionary<string, string?> CreateJwtSettings() =>
        new()
        {
            ["ConnectionStrings:Default"] = "Data Source=:memory:",
            ["Jwt:Issuer"] = "auth-app-tests",
            ["Jwt:Audience"] = "auth-app-client-tests",
            ["Jwt:SigningKey"] = "test-signing-key-with-at-least-thirty-two-bytes",
            ["Jwt:ExpirationMinutes"] = "10",
            ["Jwt:RefreshExpirationDays"] = "30"
        };

    private static JwtOptions CreateJwtOptions() => new()
    {
        Issuer = "auth-app-tests",
        Audience = "auth-app-client-tests",
        SigningKey = "test-signing-key-with-at-least-thirty-two-bytes",
        ExpirationMinutes = 10,
        RefreshExpirationDays = 30
    };

    private sealed class RefreshStoreFixture : IAsyncDisposable
    {
        private RefreshStoreFixture(
            SqliteConnection connection,
            AuthDbContext dbContext,
            User user,
            JwtOptions options)
        {
            Connection = connection;
            DbContext = dbContext;
            User = user;
            Options = options;
            Store = new SqliteRefreshSessionStore(
                dbContext,
                new RefreshTokenGenerator(),
                Microsoft.Extensions.Options.Options.Create(options));
        }

        public SqliteConnection Connection { get; }

        public AuthDbContext DbContext { get; }

        public User User { get; }

        public JwtOptions Options { get; }

        public SqliteRefreshSessionStore Store { get; }

        public static async Task<RefreshStoreFixture> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var dbContext = new AuthDbContext(
                new DbContextOptionsBuilder<AuthDbContext>()
                    .UseSqlite(connection)
                    .Options);
            await dbContext.Database.MigrateAsync();
            var user = User.Create("Ada Lovelace", "ada@example.com", "ADA@EXAMPLE.COM", "hash");
            dbContext.Users.Add(user);
            await dbContext.SaveChangesAsync();

            return new RefreshStoreFixture(connection, dbContext, user, CreateJwtOptions());
        }

        public async ValueTask DisposeAsync()
        {
            await DbContext.DisposeAsync();
            await Connection.DisposeAsync();
        }
    }
}
