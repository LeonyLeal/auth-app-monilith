namespace AuthApp.Api.Contracts.Auth;

public sealed record RegisterResponse(
    Guid Id,
    string Name,
    string Email);
