using AuthApp.Application.Common.Abstractions.Persistence;
using AuthApp.Application.Common.Errors;
using AuthApp.Domain.Users;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace AuthApp.Infrastructure.Persistence;

public sealed class SqliteUserRepository : IUserRepository
{
    private readonly AuthDbContext _dbContext;

    public SqliteUserRepository(AuthDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<User?> GetByNormalizedEmailAsync(
        string normalizedEmail,
        CancellationToken cancellationToken) =>
        _dbContext.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(
                user => user.NormalizedEmail == normalizedEmail,
                cancellationToken);

    public Task<User?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken) =>
        _dbContext.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(user => user.Id == id, cancellationToken);

    public Task<bool> ExistsByNormalizedEmailAsync(
        string normalizedEmail,
        CancellationToken cancellationToken) =>
        _dbContext.Users
            .AsNoTracking()
            .AnyAsync(
                user => user.NormalizedEmail == normalizedEmail,
                cancellationToken);

    public async Task AddAsync(User user, CancellationToken cancellationToken)
    {
        _dbContext.Users.Add(user);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsNormalizedEmailUniqueConstraint(exception))
        {
            throw new ConflictException(
                "email_already_registered",
                "Email is already registered.");
        }
    }

    public async Task UpdateAsync(User user, CancellationToken cancellationToken)
    {
        _dbContext.Users.Update(user);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsNormalizedEmailUniqueConstraint(exception))
        {
            throw new ConflictException(
                "email_already_registered",
                "Email is already registered.");
        }
    }

    private static bool IsNormalizedEmailUniqueConstraint(DbUpdateException exception)
    {
        if (exception.InnerException is not SqliteException sqliteException)
        {
            return false;
        }

        return sqliteException.SqliteExtendedErrorCode == 2067
            && sqliteException.Message.Contains("NormalizedEmail", StringComparison.Ordinal);
    }
}
