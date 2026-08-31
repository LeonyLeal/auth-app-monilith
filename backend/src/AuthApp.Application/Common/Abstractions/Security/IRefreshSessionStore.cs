using AuthApp.Application.Common.Errors;

namespace AuthApp.Application.Common.Abstractions.Security;

public sealed record RefreshSessionCreated(string RawToken, DateTime ExpiresAtUtc);

public sealed record RefreshSessionRotation(
    Guid UserId,
    Guid FamilyId,
    string NewRawToken,
    DateTime ExpiresAtUtc);

public interface IRefreshSessionStore
{
    Task<RefreshSessionCreated> CreateAsync(
        Guid userId,
        DateTime nowUtc,
        CancellationToken cancellationToken);

    /// <summary>
    /// Atomically rotates an active refresh session. Returns <see langword="null" />
    /// for ordinary unknown, expired, or revoked tokens. Throws
    /// <see cref="RefreshSessionReuseDetectedException" /> only when reuse was
    /// detected and the store has already atomically revoked the entire family.
    /// </summary>
    Task<RefreshSessionRotation?> RotateAsync(
        string rawToken,
        DateTime nowUtc,
        CancellationToken cancellationToken);

    Task RevokeAsync(
        string rawToken,
        DateTime nowUtc,
        CancellationToken cancellationToken);

    /// <summary>
    /// Revokes a family when requested by an application workflow other than
    /// reuse detection. Reuse detection is handled atomically by
    /// <see cref="RotateAsync" /> before it throws.
    /// </summary>
    Task RevokeFamilyAsync(
        Guid familyId,
        DateTime nowUtc,
        CancellationToken cancellationToken);
}
