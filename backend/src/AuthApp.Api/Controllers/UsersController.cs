using System.IdentityModel.Tokens.Jwt;
using AuthApp.Api.Contracts.Users;
using AuthApp.Application.Features.Profile;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AuthApp.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/users")]
public sealed class UsersController : ControllerBase
{
    [HttpGet("me")]
    public async Task<ActionResult<ProfileResponse>> GetMeAsync(
        [FromServices] GetProfileHandler handler,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var result = await handler.HandleAsync(userId, cancellationToken);

        return Ok(ToResponse(result));
    }

    [HttpPut("me")]
    public async Task<ActionResult<ProfileResponse>> UpdateMeAsync(
        UpdateProfileRequest request,
        [FromServices] UpdateProfileHandler handler,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var result = await handler.HandleAsync(
            new UpdateProfileCommand(
                userId,
                request.Name ?? string.Empty,
                request.Email ?? string.Empty,
                request.CurrentPassword,
                request.NewPassword,
                request.ConfirmNewPassword),
            cancellationToken);

        return Ok(ToResponse(result));
    }

    private bool TryGetUserId(out Guid userId) =>
        Guid.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out userId);

    private static ProfileResponse ToResponse(ProfileResult result) =>
        new(result.Id, result.Name, result.Email);
}
