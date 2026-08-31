using AuthApp.Domain.Auth;

namespace AuthApp.UnitTests.Features.Auth.Refresh;

public sealed class RefreshSessionTests
{
    private static readonly DateTime NowUtc = new(2026, 8, 31, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void TryRotate_links_an_active_session_to_its_replacement()
    {
        var session = CreateSession();
        var replacementId = Guid.NewGuid();

        var rotated = session.TryRotate(replacementId, NowUtc);

        Assert.True(rotated);
        Assert.Equal(replacementId, session.ReplacedById);
        Assert.Equal(NowUtc, session.RevokedAtUtc);
        Assert.Equal("rotated", session.RevocationReason);
    }

    [Fact]
    public void TryRotate_rejects_an_expired_session()
    {
        var session = CreateSession(expiresAtUtc: NowUtc);

        var rotated = session.TryRotate(Guid.NewGuid(), NowUtc);

        Assert.False(rotated);
        Assert.Null(session.ReplacedById);
        Assert.Null(session.RevokedAtUtc);
    }

    [Fact]
    public void TryRotate_rejects_a_revoked_session()
    {
        var session = CreateSession();
        session.Revoke(NowUtc, "logout");

        var rotated = session.TryRotate(Guid.NewGuid(), NowUtc.AddMinutes(1));

        Assert.False(rotated);
        Assert.Null(session.ReplacedById);
        Assert.Equal("logout", session.RevocationReason);
    }

    [Fact]
    public void TryRotate_rejects_a_reused_rotated_session()
    {
        var session = CreateSession();
        session.TryRotate(Guid.NewGuid(), NowUtc);

        var rotated = session.TryRotate(Guid.NewGuid(), NowUtc.AddMinutes(1));

        Assert.False(rotated);
        Assert.Equal("rotated", session.RevocationReason);
    }

    [Fact]
    public void Revoke_preserves_the_original_timestamp_and_reason_when_called_twice()
    {
        var session = CreateSession();
        var laterUtc = NowUtc.AddMinutes(1);

        session.Revoke(NowUtc, "family-reuse");
        session.Revoke(laterUtc, "logout");

        Assert.Equal(NowUtc, session.RevokedAtUtc);
        Assert.Equal("family-reuse", session.RevocationReason);
    }

    private static RefreshSession CreateSession(DateTime? expiresAtUtc = null) =>
        RefreshSession.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "token-hash",
            NowUtc.AddDays(-1),
            expiresAtUtc ?? NowUtc.AddDays(30));
}
