namespace AuthApp.Application.Features.Auth.Register;

public sealed record RegisterUserCommand(
    string Name,
    string Email,
    string Password,
    string ConfirmPassword);
