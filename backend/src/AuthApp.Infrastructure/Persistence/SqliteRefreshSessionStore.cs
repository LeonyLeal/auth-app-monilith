using AuthApp.Application.Common.Abstractions.Security;
using AuthApp.Application.Common.Errors;
using AuthApp.Domain.Auth;
using AuthApp.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AuthApp.Infrastructure.Persistence;

public sealed class SqliteRefreshSessionStore : IRefreshSessionStore
{
    private readonly AuthDbContext _dbContext;
    private readonly RefreshTokenGenerator _tokenGenerator;
    private readonly JwtOptions _options;

    public SqliteRefreshSessionStore(
        AuthDbContext dbContext,
        RefreshTokenGenerator tokenGenerator,
        IOptions<JwtOptions> options)
    {
        _dbContext = dbContext;
        _tokenGenerator = tokenGenerator;
        _options = options.Value;
    }

    public async Task<RefreshSessionCreated> CreateAsync(
        Guid userId,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var rawToken = _tokenGenerator.Generate();
        var expiresAtUtc = DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc)
            .AddDays(_options.RefreshExpirationDays);
        var session = RefreshSession.Create(
            userId,
            Guid.NewGuid(),
            RefreshTokenGenerator.Hash(rawToken),
            DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc),
            expiresAtUtc);

        _dbContext.RefreshSessions.Add(session);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new RefreshSessionCreated(rawToken, expiresAtUtc);
    }

    public async Task<RefreshSessionRotation?> RotateAsync(
        string rawToken,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var hash = RefreshTokenGenerator.Hash(rawToken);
        var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await using (transaction)
        {
            var session = await _dbContext.RefreshSessions.SingleOrDefaultAsync(
                item => item.TokenHash == hash,
                cancellationToken);
            var utcNow = DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc);

            if (session is null)
            {
                return null;
            }

            if (session.RevokedAtUtc is not null)
            {
                await RevokeActiveFamilySessionsAsync(
                    session.FamilyId,
                    utcNow,
                    "reuse_detected",
                    cancellationToken);
                await _dbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                throw new RefreshSessionReuseDetectedException();
            }

            if (session.ExpiresAtUtc <= utcNow)
            {
                return null;
            }

            var replacementRawToken = _tokenGenerator.Generate();
            var expiresAtUtc = utcNow.AddDays(_options.RefreshExpirationDays);
            var replacement = RefreshSession.Create(
                session.UserId,
                session.FamilyId,
                RefreshTokenGenerator.Hash(replacementRawToken),
                utcNow,
                expiresAtUtc);

            if (!session.TryRotate(replacement.Id, utcNow))
            {
                await RevokeActiveFamilySessionsAsync(
                    session.FamilyId,
                    utcNow,
                    "reuse_detected",
                    cancellationToken);
                await _dbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                throw new RefreshSessionReuseDetectedException();
            }

            _dbContext.RefreshSessions.Add(replacement);
            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return new RefreshSessionRotation(
                replacement.UserId,
                replacement.FamilyId,
                replacementRawToken,
                replacement.ExpiresAtUtc);
        }
    }

    public async Task RevokeAsync(
        string rawToken,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var hash = RefreshTokenGenerator.Hash(rawToken);
        var session = await _dbContext.RefreshSessions.SingleOrDefaultAsync(
            item => item.TokenHash == hash,
            cancellationToken);

        if (session is null || session.RevokedAtUtc is not null)
        {
            return;
        }

        session.Revoke(DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc), "logout");
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task RevokeFamilyAsync(
        Guid familyId,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        await RevokeActiveFamilySessionsAsync(
            familyId,
            DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc),
            "family_revoked",
            cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task RevokeActiveFamilySessionsAsync(
        Guid familyId,
        DateTime nowUtc,
        string reason,
        CancellationToken cancellationToken)
    {
        var activeSessions = await _dbContext.RefreshSessions
            .Where(session => session.FamilyId == familyId && session.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);

        foreach (var activeSession in activeSessions)
        {
            activeSession.Revoke(nowUtc, reason);
        }
    }
}
