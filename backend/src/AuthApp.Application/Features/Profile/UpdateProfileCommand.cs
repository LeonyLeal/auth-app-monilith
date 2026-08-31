namespace AuthApp.Application.Features.Profile;

public sealed record UpdateProfileCommand
{
    public UpdateProfileCommand(
        Guid userId,
        string name,
        string email,
        string? currentPassword,
        string? newPassword,
        string? confirmNewPassword)
    {
        UserId = userId;
        Name = name;
        Email = email;
        CurrentPassword = currentPassword;
        NewPassword = newPassword;
        ConfirmNewPassword = confirmNewPassword;
    }

    public Guid UserId { get; }

    public string Name { get; }

    public string Email { get; }

    public string? CurrentPassword { get; }

    public string? NewPassword { get; }

    public string? ConfirmNewPassword { get; }
}
