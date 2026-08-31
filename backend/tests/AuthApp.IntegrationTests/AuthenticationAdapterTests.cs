using AuthApp.Domain.Users;
using AuthApp.Infrastructure.Persistence;
using AuthApp.Infrastructure.Security;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace AuthApp.IntegrationTests;

public sealed class AuthenticationAdapterTests
{
    [Fact]
    public void PlatformPasswordHasher_accepts_matching_password_and_rejects_wrong_password()
    {
        var passwordHasher = new PlatformPasswordHasher();
        const string password = "adapter-test-password";

        var passwordHash = passwordHasher.Hash(password);

        Assert.True(passwordHasher.Verify(password, passwordHash));
        Assert.False(passwordHasher.Verify("wrong-adapter-test-password", passwordHash));
    }

    [Fact]
    public async Task SqliteUserRepository_returns_users_by_normalized_email_and_id()
    {
        using var cancellationSource = new CancellationTokenSource();
        var cancellationToken = cancellationSource.Token;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken);

        var options = new DbContextOptionsBuilder<AuthDbContext>()
            .UseSqlite(connection)
            .Options;
        var user = User.Create(
            "Ada Lovelace",
            "ada@example.com",
            "ADA@EXAMPLE.COM",
            "hash-for-adapter-test");

        await using var dbContext = new AuthDbContext(options);
        await dbContext.Database.MigrateAsync(cancellationToken);
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync(cancellationToken);

        var repository = new SqliteUserRepository(dbContext);
        var byEmail = await repository.GetByNormalizedEmailAsync(
            user.NormalizedEmail,
            cancellationToken);
        var byId = await repository.GetByIdAsync(user.Id, cancellationToken);
        var unknown = await repository.GetByIdAsync(Guid.NewGuid(), cancellationToken);

        Assert.NotNull(byEmail);
        Assert.Equal(user.Id, byEmail.Id);
        Assert.NotNull(byId);
        Assert.Equal(user.NormalizedEmail, byId.NormalizedEmail);
        Assert.Null(unknown);
    }
}
