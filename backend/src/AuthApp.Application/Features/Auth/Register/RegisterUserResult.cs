namespace AuthApp.Application.Features.Auth.Register;

public sealed record RegisterUserResult(
    Guid Id,
    string Name,
    string Email);
