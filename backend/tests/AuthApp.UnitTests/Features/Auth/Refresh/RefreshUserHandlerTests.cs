using AuthApp.Application.Common.Abstractions.Persistence;
using AuthApp.Application.Common.Abstractions.Security;
using AuthApp.Application.Common.Errors;
using AuthApp.Application.Features.Auth.Logout;
using AuthApp.Application.Features.Auth.Refresh;
using AuthApp.Domain.Users;

namespace AuthApp.UnitTests.Features.Auth.Refresh;

public sealed class RefreshUserHandlerTests
{
    [Fact]
    public async Task HandleAsync_rotates_the_supplied_raw_token_and_returns_new_session_data()
    {
        var user = CreateUser();
        var accessExpiry = new DateTime(2026, 8, 31, 12, 10, 0, DateTimeKind.Utc);
        var refreshExpiry = new DateTime(2026, 9, 30, 12, 0, 0, DateTimeKind.Utc);
        var sessions = new FakeRefreshSessionStore(
            new RefreshSessionRotation(user.Id, Guid.NewGuid(), "replacement-token", refreshExpiry));
        var accessTokens = new FakeAccessTokenService(new AccessTokenResult("access-token", accessExpiry));
        var handler = new RefreshUserHandler(new FakeUserRepository(user), accessTokens, sessions);

        var result = await handler.HandleAsync(new RefreshUserCommand("opaque-token"), CancellationToken.None);

        Assert.Equal(user.Id, result.Id);
        Assert.Equal(user.Name, result.Name);
        Assert.Equal(user.Email, result.Email);
        Assert.Equal("access-token", result.AccessToken);
        Assert.Equal(accessExpiry, result.AccessTokenExpiresAtUtc);
        Assert.Equal("replacement-token", result.RefreshToken);
        Assert.Equal(refreshExpiry, result.RefreshTokenExpiresAtUtc);
        Assert.Equal("opaque-token", sessions.LastRotatedRawToken);
        Assert.Equal(1, accessTokens.CreateCallCount);
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("expired")]
    [InlineData("revoked")]
    public async Task HandleAsync_rejects_an_invalid_session_without_creating_an_access_token(string invalidToken)
    {
        var accessTokens = new FakeAccessTokenService(new AccessTokenResult("access-token", DateTime.UtcNow.AddMinutes(10)));
        var handler = new RefreshUserHandler(
            new FakeUserRepository(null),
            accessTokens,
            new FakeRefreshSessionStore(rotation: null));

        var error = await Assert.ThrowsAsync<InvalidSessionException>(() =>
            handler.HandleAsync(new RefreshUserCommand(invalidToken), CancellationToken.None));

        Assert.Equal("invalid_session", error.Code);
        Assert.Equal(0, accessTokens.CreateCallCount);
    }

    [Fact]
    public async Task HandleAsync_maps_atomically_revoked_family_reuse_to_invalid_session_without_creating_tokens()
    {
        var accessTokens = new FakeAccessTokenService(new AccessTokenResult("access-token", DateTime.UtcNow.AddMinutes(10)));
        var sessions = new FakeRefreshSessionStore(
            rotation: null,
            rotateException: new RefreshSessionReuseDetectedException());
        var handler = new RefreshUserHandler(new FakeUserRepository(null), accessTokens, sessions);

        var error = await Assert.ThrowsAsync<InvalidSessionException>(() =>
            handler.HandleAsync(new RefreshUserCommand("reused-token"), CancellationToken.None));

        Assert.Equal("invalid_session", error.Code);
        Assert.Equal(0, accessTokens.CreateCallCount);
        Assert.Equal(0, sessions.RevokeFamilyCallCount);
    }

    [Fact]
    public async Task HandleAsync_propagates_cancellation_from_rotation_without_creating_tokens_or_revoking_the_family()
    {
        var cancellation = new OperationCanceledException();
        var accessTokens = new FakeAccessTokenService(new AccessTokenResult("access-token", DateTime.UtcNow.AddMinutes(10)));
        var sessions = new FakeRefreshSessionStore(rotation: null, rotateException: cancellation);
        var handler = new RefreshUserHandler(new FakeUserRepository(null), accessTokens, sessions);

        var error = await Assert.ThrowsAsync<OperationCanceledException>(() =>
            handler.HandleAsync(new RefreshUserCommand("opaque-token"), CancellationToken.None));

        Assert.Same(cancellation, error);
        Assert.Equal(0, accessTokens.CreateCallCount);
        Assert.Equal(0, sessions.RevokeFamilyCallCount);
    }

    [Fact]
    public async Task HandleAsync_propagates_unrelated_rotation_failures_without_creating_tokens_or_revoking_the_family()
    {
        var failure = new InvalidOperationException("store failure");
        var accessTokens = new FakeAccessTokenService(new AccessTokenResult("access-token", DateTime.UtcNow.AddMinutes(10)));
        var sessions = new FakeRefreshSessionStore(rotation: null, rotateException: failure);
        var handler = new RefreshUserHandler(new FakeUserRepository(null), accessTokens, sessions);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.HandleAsync(new RefreshUserCommand("opaque-token"), CancellationToken.None));

        Assert.Same(failure, error);
        Assert.Equal(0, accessTokens.CreateCallCount);
        Assert.Equal(0, sessions.RevokeFamilyCallCount);
    }

    [Fact]
    public async Task HandleAsync_rejects_a_rotation_when_its_user_is_missing()
    {
        var accessTokens = new FakeAccessTokenService(new AccessTokenResult("access-token", DateTime.UtcNow.AddMinutes(10)));
        var handler = new RefreshUserHandler(
            new FakeUserRepository(null),
            accessTokens,
            new FakeRefreshSessionStore(new RefreshSessionRotation(
                Guid.NewGuid(), Guid.NewGuid(), "replacement-token", DateTime.UtcNow.AddDays(30))));

        var error = await Assert.ThrowsAsync<InvalidSessionException>(() =>
            handler.HandleAsync(new RefreshUserCommand("opaque-token"), CancellationToken.None));

        Assert.Equal("invalid_session", error.Code);
        Assert.Equal(0, accessTokens.CreateCallCount);
    }

    [Fact]
    public async Task RevokeAsync_ignores_a_missing_token()
    {
        var sessions = new FakeRefreshSessionStore(rotation: null);
        var handler = new RevokeRefreshSessionHandler(sessions);

        await handler.HandleAsync(null, CancellationToken.None);

        Assert.Null(sessions.LastRevokedRawToken);
    }

    [Fact]
    public async Task RevokeAsync_delegates_repeated_supplied_tokens_without_disclosing_session_existence()
    {
        var sessions = new FakeRefreshSessionStore(rotation: null);
        var handler = new RevokeRefreshSessionHandler(sessions);

        await handler.HandleAsync("opaque-token", CancellationToken.None);
        await handler.HandleAsync("opaque-token", CancellationToken.None);

        Assert.Equal("opaque-token", sessions.LastRevokedRawToken);
        Assert.Equal(["opaque-token", "opaque-token"], sessions.RevokedRawTokens);
        Assert.Equal(2, sessions.RevokeCallCount);
    }

    private static User CreateUser() =>
        User.Create("Ada Lovelace", "ada@example.com", "ADA@EXAMPLE.COM", "hash:secret123");

    private sealed class FakeUserRepository(User? user) : IUserRepository
    {
        public Task<User?> GetByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken) =>
            Task.FromResult<User?>(null);

        public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(user?.Id == id ? user : null);

        public Task<bool> ExistsByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken) =>
            Task.FromResult(false);

        public Task AddAsync(User user, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task UpdateAsync(User user, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class FakeAccessTokenService(AccessTokenResult result) : IAccessTokenService
    {
        public int CreateCallCount { get; private set; }

        public AccessTokenResult Create(User user, DateTime nowUtc)
        {
            CreateCallCount++;
            return result;
        }
    }

    private sealed class FakeRefreshSessionStore(
        RefreshSessionRotation? rotation,
        Exception? rotateException = null) : IRefreshSessionStore
    {
        public string? LastRotatedRawToken { get; private set; }

        public string? LastRevokedRawToken { get; private set; }

        public List<string> RevokedRawTokens { get; } = [];

        public int RevokeCallCount { get; private set; }

        public int RevokeFamilyCallCount { get; private set; }

        public Task<RefreshSessionCreated> CreateAsync(Guid userId, DateTime nowUtc, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<RefreshSessionRotation?> RotateAsync(string rawToken, DateTime nowUtc, CancellationToken cancellationToken)
        {
            LastRotatedRawToken = rawToken;

            if (rotateException is not null)
            {
                throw rotateException;
            }

            return Task.FromResult(rotation);
        }

        public Task RevokeAsync(string rawToken, DateTime nowUtc, CancellationToken cancellationToken)
        {
            LastRevokedRawToken = rawToken;
            RevokedRawTokens.Add(rawToken);
            RevokeCallCount++;
            return Task.CompletedTask;
        }

        public Task RevokeFamilyAsync(Guid familyId, DateTime nowUtc, CancellationToken cancellationToken)
        {
            RevokeFamilyCallCount++;
            return Task.CompletedTask;
        }
    }
}
