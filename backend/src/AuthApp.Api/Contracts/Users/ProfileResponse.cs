namespace AuthApp.Api.Contracts.Users;

public sealed record ProfileResponse(Guid Id, string Name, string Email);
