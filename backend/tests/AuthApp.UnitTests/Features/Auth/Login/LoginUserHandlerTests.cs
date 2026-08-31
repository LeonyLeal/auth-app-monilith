using AuthApp.Application.Common.Errors;
using AuthApp.Application.Common.Abstractions.Security;
using AuthApp.Application.Features.Auth.Login;
using AuthApp.Domain.Users;

namespace AuthApp.UnitTests.Features.Auth.Login;

public sealed class LoginUserHandlerTests
{
    [Fact]
    public async Task HandleAsync_returns_trimmed_user_data_and_transient_token_results_for_valid_credentials()
    {
        var user = User.Create(
            "Ada Lovelace",
            "Ada@example.com",
            "ADA@EXAMPLE.COM",
            "hash:secret123");
        var accessExpiresAtUtc = new DateTime(2026, 8, 31, 12, 10, 0, DateTimeKind.Utc);
        var refreshExpiresAtUtc = new DateTime(2026, 9, 30, 12, 0, 0, DateTimeKind.Utc);
        var repository = new FakeUserRepository(user);
        var accessTokens = new FakeAccessTokenService(
            new AccessTokenResult("access-token", accessExpiresAtUtc));
        var sessions = new FakeRefreshSessionStore(
            new RefreshSessionCreated("refresh-token", refreshExpiresAtUtc));
        var passwordHasher = new FakePasswordHasher(true);
        var handler = new LoginUserHandler(
            repository,
            passwordHasher,
            accessTokens,
            sessions);

        var result = await handler.HandleAsync(
            new LoginUserCommand("  Ada@example.com  ", "secret123"),
            CancellationToken.None);

        Assert.Equal(user.Id, result.Id);
        Assert.Equal("Ada Lovelace", result.Name);
        Assert.Equal("Ada@example.com", result.Email);
        Assert.Equal("access-token", result.AccessToken);
        Assert.Equal(accessExpiresAtUtc, result.AccessTokenExpiresAtUtc);
        Assert.Equal("refresh-token", result.RefreshToken);
        Assert.Equal(refreshExpiresAtUtc, result.RefreshTokenExpiresAtUtc);
        Assert.Equal("ADA@EXAMPLE.COM", repository.LastNormalizedEmail);
        Assert.Equal("secret123", passwordHasher.LastPassword);
        Assert.Equal(user.PasswordHash, passwordHasher.LastPasswordHash);
        Assert.Equal(1, passwordHasher.VerifyCallCount);
        Assert.Equal(1, accessTokens.CreateCallCount);
        Assert.Equal(1, sessions.CreateCallCount);
    }

    [Fact]
    public async Task HandleAsync_rejects_unknown_email_with_invalid_credentials_without_creating_tokens_or_session()
    {
        var accessTokens = new FakeAccessTokenService(
            new AccessTokenResult("access-token", DateTime.UtcNow.AddMinutes(10)));
        var sessions = new FakeRefreshSessionStore(
            new RefreshSessionCreated("refresh-token", DateTime.UtcNow.AddDays(30)));
        var repository = new FakeUserRepository();
        var passwordHasher = new FakePasswordHasher(true);
        var handler = new LoginUserHandler(
            repository,
            passwordHasher,
            accessTokens,
            sessions);

        var error = await Assert.ThrowsAsync<AuthenticationException>(() =>
            handler.HandleAsync(
                new LoginUserCommand("  unknown@example.com  ", "secret123"),
                CancellationToken.None));

        Assert.Equal("invalid_credentials", error.Code);
        Assert.Equal("UNKNOWN@EXAMPLE.COM", repository.LastNormalizedEmail);
        Assert.Equal(0, passwordHasher.VerifyCallCount);
        Assert.Equal(0, accessTokens.CreateCallCount);
        Assert.Equal(0, sessions.CreateCallCount);
    }

    [Fact]
    public async Task HandleAsync_rejects_wrong_password_with_invalid_credentials_without_creating_tokens_or_session()
    {
        var user = User.Create(
            "Ada Lovelace",
            "Ada@example.com",
            "ADA@EXAMPLE.COM",
            "hash:secret123");
        var accessTokens = new FakeAccessTokenService(
            new AccessTokenResult("access-token", DateTime.UtcNow.AddMinutes(10)));
        var sessions = new FakeRefreshSessionStore(
            new RefreshSessionCreated("refresh-token", DateTime.UtcNow.AddDays(30)));
        var repository = new FakeUserRepository(user);
        var passwordHasher = new FakePasswordHasher(false);
        var handler = new LoginUserHandler(
            repository,
            passwordHasher,
            accessTokens,
            sessions);

        var error = await Assert.ThrowsAsync<AuthenticationException>(() =>
            handler.HandleAsync(
                new LoginUserCommand("  Ada@example.com  ", "wrong-password"),
                CancellationToken.None));

        Assert.Equal("invalid_credentials", error.Code);
        Assert.Equal("ADA@EXAMPLE.COM", repository.LastNormalizedEmail);
        Assert.Equal("wrong-password", passwordHasher.LastPassword);
        Assert.Equal(user.PasswordHash, passwordHasher.LastPasswordHash);
        Assert.Equal(1, passwordHasher.VerifyCallCount);
        Assert.Equal(0, accessTokens.CreateCallCount);
        Assert.Equal(0, sessions.CreateCallCount);
    }
}
