using AuthApp.Api.Contracts.Auth;
using AuthApp.Application.Features.Auth.Register;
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
}
