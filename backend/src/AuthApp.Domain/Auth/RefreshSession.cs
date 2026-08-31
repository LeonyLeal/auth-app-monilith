namespace AuthApp.Domain.Auth;

public sealed class RefreshSession
{
    private RefreshSession()
    {
        TokenHash = string.Empty;
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public Guid FamilyId { get; private set; }

    public string TokenHash { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime ExpiresAtUtc { get; private set; }

    public Guid? ReplacedById { get; private set; }

    public DateTime? RevokedAtUtc { get; private set; }

    public string? RevocationReason { get; private set; }

    public static RefreshSession Create(
        Guid userId,
        Guid familyId,
        string tokenHash,
        DateTime createdAtUtc,
        DateTime expiresAtUtc) =>
        new()
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            FamilyId = familyId,
            TokenHash = tokenHash,
            CreatedAtUtc = createdAtUtc,
            ExpiresAtUtc = expiresAtUtc
        };

    public bool TryRotate(Guid replacementId, DateTime nowUtc)
    {
        if (RevokedAtUtc is not null || ExpiresAtUtc <= nowUtc)
        {
            return false;
        }

        ReplacedById = replacementId;
        Revoke(nowUtc, "rotated");
        return true;
    }

    public void Revoke(DateTime revokedAtUtc, string reason)
    {
        if (RevokedAtUtc is not null)
        {
            return;
        }

        RevokedAtUtc = revokedAtUtc;
        RevocationReason = reason;
    }
}
