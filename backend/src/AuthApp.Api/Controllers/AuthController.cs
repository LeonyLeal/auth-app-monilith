using System.IdentityModel.Tokens.Jwt;
using AuthApp.Api.Authentication;
using AuthApp.Api.Contracts.Auth;
using AuthApp.Application.Common.Abstractions.Persistence;
using AuthApp.Application.Common.Errors;
using AuthApp.Application.Features.Auth.Login;
using AuthApp.Application.Features.Auth.Logout;
using AuthApp.Application.Features.Auth.Refresh;
using AuthApp.Application.Features.Auth.Register;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AuthApp.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    [HttpPost("register")]
    public async Task<ActionResult<RegisterResponse>> RegisterAsync(
        RegisterRequest request,
        [FromServices] RegisterUserHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new RegisterUserCommand(
                request.Name ?? string.Empty,
                request.Email ?? string.Empty,
                request.Password ?? string.Empty,
                request.ConfirmPassword ?? string.Empty),
            cancellationToken);

        var response = new RegisterResponse(result.Id, result.Name, result.Email);

        return Created("/api/auth/register", response);
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> LoginAsync(
        LoginRequest request,
        [FromServices] LoginUserHandler handler,
        [FromServices] RefreshCookieOptions refreshCookieOptions,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new LoginUserCommand(
                request.Email ?? string.Empty,
                request.Password ?? string.Empty),
            cancellationToken);

        AppendRefreshCookie(result.RefreshToken, result.RefreshTokenExpiresAtUtc, refreshCookieOptions);

        return Ok(AuthResponse.From(result));
    }

    [AllowAnonymous]
    [HttpPost("refresh")]
    public async Task<ActionResult<AuthResponse>> RefreshAsync(
        [FromServices] RefreshUserHandler handler,
        [FromServices] RefreshCookieOptions refreshCookieOptions,
        [FromServices] SameOriginValidator sameOriginValidator,
        CancellationToken cancellationToken)
    {
        sameOriginValidator.EnsureSameOrigin(Request);
        var rawRefreshToken = Request.Cookies[RefreshCookieOptions.CookieName]
            ?? throw new InvalidSessionException();
        var result = await handler.HandleAsync(
            new RefreshUserCommand(rawRefreshToken),
            cancellationToken);

        AppendRefreshCookie(result.RefreshToken, result.RefreshTokenExpiresAtUtc, refreshCookieOptions);

        return Ok(AuthResponse.From(result));
    }

    [AllowAnonymous]
    [HttpPost("logout")]
    public async Task<IActionResult> LogoutAsync(
        [FromServices] RevokeRefreshSessionHandler handler,
        [FromServices] RefreshCookieOptions refreshCookieOptions,
        [FromServices] SameOriginValidator sameOriginValidator,
        CancellationToken cancellationToken)
    {
        sameOriginValidator.EnsureSameOrigin(Request);
        await handler.HandleAsync(
            Request.Cookies[RefreshCookieOptions.CookieName],
            cancellationToken);
        Response.Cookies.Delete(RefreshCookieOptions.CookieName, refreshCookieOptions.CreateDeletion());

        return NoContent();
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<MeResponse>> MeAsync(
        [FromServices] IUserRepository userRepository,
        CancellationToken cancellationToken)
    {
        var subject = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

        if (!Guid.TryParse(subject, out var userId))
        {
            return Unauthorized();
        }

        var user = await userRepository.GetByIdAsync(userId, cancellationToken);

        return user is null
            ? Unauthorized()
            : Ok(new MeResponse(user.Id, user.Name, user.Email));
    }

    private void AppendRefreshCookie(
        string refreshToken,
        DateTime expiresAtUtc,
        RefreshCookieOptions refreshCookieOptions)
    {
        Response.Cookies.Append(
            RefreshCookieOptions.CookieName,
            refreshToken,
            refreshCookieOptions.Create(expiresAtUtc));
    }
}
