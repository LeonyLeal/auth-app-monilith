using AuthApp.Application.Common.Abstractions.Persistence;
using AuthApp.Application.Common.Abstractions.Security;
using AuthApp.Application.Common.Errors;
using AuthApp.Domain.Users;

namespace AuthApp.Application.Features.Auth.Refresh;

public sealed class RefreshUserHandler
{
    private readonly IUserRepository _userRepository;
    private readonly IAccessTokenService _accessTokenService;
    private readonly IRefreshSessionStore _refreshSessionStore;

    public RefreshUserHandler(
        IUserRepository userRepository,
        IAccessTokenService accessTokenService,
        IRefreshSessionStore refreshSessionStore)
    {
        _userRepository = userRepository;
        _accessTokenService = accessTokenService;
        _refreshSessionStore = refreshSessionStore;
    }

    public async Task<RefreshUserResult> HandleAsync(
        RefreshUserCommand command,
        CancellationToken cancellationToken)
    {
        var nowUtc = DateTime.UtcNow;
        RefreshSessionRotation? rotation;

        try
        {
            rotation = await _refreshSessionStore.RotateAsync(
                command.RawToken,
                nowUtc,
                cancellationToken);
        }
        catch (RefreshSessionReuseDetectedException)
        {
            throw new InvalidSessionException();
        }

        if (rotation is null)
        {
            throw new InvalidSessionException();
        }

        var user = await _userRepository.GetByIdAsync(rotation.UserId, cancellationToken)
            ?? throw new InvalidSessionException();
        var accessToken = _accessTokenService.Create(user, nowUtc);

        return RefreshUserResult.From(user, accessToken, rotation);
    }
}

public sealed record RefreshUserResult(
    Guid Id,
    string Name,
    string Email,
    string AccessToken,
    DateTime AccessTokenExpiresAtUtc,
    string RefreshToken,
    DateTime RefreshTokenExpiresAtUtc)
{
    public static RefreshUserResult From(
        User user,
        AccessTokenResult accessToken,
        RefreshSessionRotation rotation) =>
        new(
            user.Id,
            user.Name,
            user.Email,
            accessToken.Token,
            accessToken.ExpiresAtUtc,
            rotation.NewRawToken,
            rotation.ExpiresAtUtc);
}
