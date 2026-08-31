using AuthApp.Application.Common.Abstractions.Security;
using AuthApp.Application.Common.Errors;
using AuthApp.Domain.Auth;
using AuthApp.Infrastructure.Security;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Data;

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
        var connection = (SqliteConnection)_dbContext.Database.GetDbConnection();
        var closeConnectionAfterTransaction = connection.State != ConnectionState.Open;

        if (closeConnectionAfterTransaction)
        {
            await _dbContext.Database.OpenConnectionAsync(cancellationToken);
        }

        try
        {
            // SQLite deferred transactions can both read the active row and then
            // deadlock while upgrading to writers. Acquiring the write lock here
            // serializes the read/CAS/replacement transaction deterministically.
            await using var sqliteTransaction = connection.BeginTransaction(
                IsolationLevel.Serializable,
                deferred: false);
            await using var contextTransaction = await _dbContext.Database.UseTransactionAsync(
                sqliteTransaction,
                cancellationToken);

            var session = await _dbContext.RefreshSessions
                .AsNoTracking()
                .SingleOrDefaultAsync(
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
                await sqliteTransaction.CommitAsync(cancellationToken);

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

            var affectedRows = await _dbContext.RefreshSessions
                .Where(item =>
                    item.Id == session.Id
                    && item.RevokedAtUtc == null
                    && item.ExpiresAtUtc > utcNow)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(item => item.ReplacedById, replacement.Id)
                        .SetProperty(item => item.RevokedAtUtc, utcNow)
                        .SetProperty(item => item.RevocationReason, "rotated"),
                    cancellationToken);

            if (affectedRows == 0)
            {
                var current = await _dbContext.RefreshSessions
                    .AsNoTracking()
                    .SingleOrDefaultAsync(item => item.Id == session.Id, cancellationToken);

                if (current?.RevokedAtUtc is not null)
                {
                    await RevokeActiveFamilySessionsAsync(
                        current.FamilyId,
                        utcNow,
                        "reuse_detected",
                        cancellationToken);
                    await _dbContext.SaveChangesAsync(cancellationToken);
                    await sqliteTransaction.CommitAsync(cancellationToken);

                    throw new RefreshSessionReuseDetectedException();
                }

                if (current is null || current.ExpiresAtUtc <= utcNow)
                {
                    return null;
                }

                throw new InvalidOperationException(
                    "Refresh session rotation compare-and-swap did not transition an active session.");
            }

            _dbContext.RefreshSessions.Add(replacement);
            await _dbContext.SaveChangesAsync(cancellationToken);
            await sqliteTransaction.CommitAsync(cancellationToken);

            return new RefreshSessionRotation(
                replacement.UserId,
                replacement.FamilyId,
                replacementRawToken,
                replacement.ExpiresAtUtc);
        }
        finally
        {
            if (closeConnectionAfterTransaction)
            {
                await _dbContext.Database.CloseConnectionAsync();
            }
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
