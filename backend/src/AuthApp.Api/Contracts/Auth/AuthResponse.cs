using AuthApp.Application.Features.Auth.Login;
using AuthApp.Application.Features.Auth.Refresh;

namespace AuthApp.Api.Contracts.Auth;

public sealed record AuthResponse(
    string AccessToken,
    DateTime ExpiresAtUtc,
    AuthenticatedUserResponse User)
{
    public static AuthResponse From(LoginUserResult result) =>
        new(
            result.AccessToken,
            result.AccessTokenExpiresAtUtc,
            new AuthenticatedUserResponse(result.Id, result.Name, result.Email));

    public static AuthResponse From(RefreshUserResult result) =>
        new(
            result.AccessToken,
            result.AccessTokenExpiresAtUtc,
            new AuthenticatedUserResponse(result.Id, result.Name, result.Email));
}

public sealed record AuthenticatedUserResponse(
    Guid Id,
    string Name,
    string Email);
