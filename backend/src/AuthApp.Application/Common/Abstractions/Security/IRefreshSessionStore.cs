namespace AuthApp.Application.Common.Abstractions.Security;

public sealed record RefreshSessionCreated(string RawToken, DateTime ExpiresAtUtc);

public sealed record RefreshSessionRotation;

public interface IRefreshSessionStore
{
    Task<RefreshSessionCreated> CreateAsync(
        Guid userId,
        DateTime nowUtc,
        CancellationToken cancellationToken);

    Task<RefreshSessionRotation?> RotateAsync(
        string rawToken,
        DateTime nowUtc,
        CancellationToken cancellationToken);

    Task RevokeAsync(
        string rawToken,
        DateTime nowUtc,
        CancellationToken cancellationToken);

    Task RevokeFamilyAsync(
        Guid familyId,
        DateTime nowUtc,
        CancellationToken cancellationToken);
}
