using AuthApp.Application.Common.Abstractions.Persistence;
using AuthApp.Application.Common.Abstractions.Security;
using AuthApp.Application.Common.Errors;

namespace AuthApp.Application.Features.Auth.Login;

public sealed class LoginUserHandler
{
    private readonly IUserRepository _userRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IAccessTokenService _accessTokenService;
    private readonly IRefreshSessionStore _refreshSessionStore;

    public LoginUserHandler(
        IUserRepository userRepository,
        IPasswordHasher passwordHasher,
        IAccessTokenService accessTokenService,
        IRefreshSessionStore refreshSessionStore)
    {
        _userRepository = userRepository;
        _passwordHasher = passwordHasher;
        _accessTokenService = accessTokenService;
        _refreshSessionStore = refreshSessionStore;
    }

    public async Task<LoginUserResult> HandleAsync(
        LoginUserCommand command,
        CancellationToken cancellationToken)
    {
        var normalizedEmail = command.Email.Trim().ToUpperInvariant();
        var user = await _userRepository.GetByNormalizedEmailAsync(
            normalizedEmail,
            cancellationToken);

        if (user is null || !_passwordHasher.Verify(command.Password, user.PasswordHash))
        {
            throw new AuthenticationException();
        }

        var nowUtc = DateTime.UtcNow;
        var accessToken = _accessTokenService.Create(user, nowUtc);
        var refreshSession = await _refreshSessionStore.CreateAsync(
            user.Id,
            nowUtc,
            cancellationToken);

        return LoginUserResult.From(user, accessToken, refreshSession);
    }
}
