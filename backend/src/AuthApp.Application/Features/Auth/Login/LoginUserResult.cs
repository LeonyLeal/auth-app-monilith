using AuthApp.Application.Common.Abstractions.Security;
using AuthApp.Domain.Users;

namespace AuthApp.Application.Features.Auth.Login;

public sealed record LoginUserResult(
    Guid Id,
    string Name,
    string Email,
    string AccessToken,
    DateTime AccessTokenExpiresAtUtc,
    string RefreshToken,
    DateTime RefreshTokenExpiresAtUtc)
{
    public static LoginUserResult From(
        User user,
        AccessTokenResult accessToken,
        RefreshSessionCreated refreshSession) =>
        new(
            user.Id,
            user.Name,
            user.Email,
            accessToken.Token,
            accessToken.ExpiresAtUtc,
            refreshSession.RawToken,
            refreshSession.ExpiresAtUtc);
}
