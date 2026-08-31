namespace AuthApp.Api.Contracts.Users;

public sealed class UpdateProfileRequest
{
    public string? Name { get; init; }

    public string? Email { get; init; }

    public string? CurrentPassword { get; init; }

    public string? NewPassword { get; init; }

    public string? ConfirmNewPassword { get; init; }
}
