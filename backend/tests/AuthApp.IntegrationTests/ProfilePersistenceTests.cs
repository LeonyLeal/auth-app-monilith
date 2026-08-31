using AuthApp.Application.Common.Errors;
using AuthApp.Domain.Users;
using AuthApp.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace AuthApp.IntegrationTests;

public sealed class ProfilePersistenceTests
{
    [Fact]
    public async Task SqliteUserRepository_persists_updates_to_a_detached_user()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AuthDbContext>()
            .UseSqlite(connection)
            .Options;

        await using (var migrationContext = new AuthDbContext(options))
        {
            await migrationContext.Database.MigrateAsync();
        }

        var user = User.Create("Ada Lovelace", "ada@example.com", "ADA@EXAMPLE.COM", "hash-1");
        var otherUser = User.Create("Grace Hopper", "grace@example.com", "GRACE@EXAMPLE.COM", "hash-2");

        await using (var seedContext = new AuthDbContext(options))
        {
            var repository = new SqliteUserRepository(seedContext);
            await repository.AddAsync(user, CancellationToken.None);
            await repository.AddAsync(otherUser, CancellationToken.None);
        }

        await using (var updateContext = new AuthDbContext(options))
        {
            var repository = new SqliteUserRepository(updateContext);
            var detachedUser = await repository.GetByIdAsync(user.Id, CancellationToken.None);

            Assert.NotNull(detachedUser);
            detachedUser.UpdateProfile(
                "Ada Byron Lovelace",
                "ada.byron@example.com",
                "ADA.BYRON@EXAMPLE.COM",
                "hash-2",
                DateTime.UtcNow);

            await repository.UpdateAsync(detachedUser, CancellationToken.None);
        }

        await using var freshContext = new AuthDbContext(options);
        var freshRepository = new SqliteUserRepository(freshContext);
        var updatedUser = await freshRepository.GetByIdAsync(user.Id, CancellationToken.None);

        Assert.NotNull(updatedUser);
        Assert.Equal("Ada Byron Lovelace", updatedUser.Name);
        Assert.Equal("ada.byron@example.com", updatedUser.Email);
        Assert.Equal("ADA.BYRON@EXAMPLE.COM", updatedUser.NormalizedEmail);
        Assert.Equal("hash-2", updatedUser.PasswordHash);
    }

    [Fact]
    public async Task SqliteUserRepository_translates_normalized_email_conflicts_when_updating()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AuthDbContext>()
            .UseSqlite(connection)
            .Options;

        await using (var migrationContext = new AuthDbContext(options))
        {
            await migrationContext.Database.MigrateAsync();
        }

        var firstUser = User.Create("Ada Lovelace", "ada@example.com", "ADA@EXAMPLE.COM", "hash-1");
        var secondUser = User.Create("Grace Hopper", "grace@example.com", "GRACE@EXAMPLE.COM", "hash-2");

        await using (var seedContext = new AuthDbContext(options))
        {
            var repository = new SqliteUserRepository(seedContext);
            await repository.AddAsync(firstUser, CancellationToken.None);
            await repository.AddAsync(secondUser, CancellationToken.None);
        }

        await using (var updateContext = new AuthDbContext(options))
        {
            var updateRepository = new SqliteUserRepository(updateContext);
            var detachedUser = await updateRepository.GetByIdAsync(firstUser.Id, CancellationToken.None);

            Assert.NotNull(detachedUser);
            detachedUser.UpdateProfile(
                "Ada Byron Lovelace",
                "grace@example.com",
                secondUser.NormalizedEmail,
                "updated-hash",
                DateTime.UtcNow);

            var error = await Assert.ThrowsAsync<ConflictException>(() =>
                updateRepository.UpdateAsync(detachedUser, CancellationToken.None));

            Assert.Equal("email_already_registered", error.Code);
        }

        await using var freshContext = new AuthDbContext(options);
        var freshRepository = new SqliteUserRepository(freshContext);
        var unchangedUser = await freshRepository.GetByIdAsync(firstUser.Id, CancellationToken.None);

        Assert.NotNull(unchangedUser);
        Assert.Equal("Ada Lovelace", unchangedUser.Name);
        Assert.Equal("ada@example.com", unchangedUser.Email);
        Assert.Equal("ADA@EXAMPLE.COM", unchangedUser.NormalizedEmail);
        Assert.Equal("hash-1", unchangedUser.PasswordHash);
    }
}
