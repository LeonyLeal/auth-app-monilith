namespace AuthApp.Api.Contracts.Auth;

public sealed record MeResponse(
    Guid Id,
    string Name,
    string Email);
