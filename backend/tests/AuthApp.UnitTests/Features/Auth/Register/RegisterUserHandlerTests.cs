using AuthApp.Application.Common.Abstractions.Persistence;
using AuthApp.Application.Common.Abstractions.Security;
using AuthApp.Application.Common.Errors;
using AuthApp.Application.Features.Auth.Register;
using AuthApp.Domain.Users;

namespace AuthApp.UnitTests.Features.Auth.Register;

public sealed class RegisterUserHandlerTests
{
    [Fact]
    public async Task HandleAsync_creates_user_with_trimmed_values_and_hashed_password()
    {
        var repository = new FakeUserRepository();
        var hasher = new FakePasswordHasher();
        var handler = new RegisterUserHandler(repository, hasher);

        var result = await handler.HandleAsync(
            new RegisterUserCommand(
                "  Ada Lovelace  ",
                " Ada@Example.com ",
                "secret123",
                "secret123"),
            CancellationToken.None);

        var persistedUser = Assert.Single(repository.Users);

        Assert.NotEqual(Guid.Empty, result.Id);
        Assert.Equal(persistedUser.Id, result.Id);
        Assert.Equal("Ada Lovelace", result.Name);
        Assert.Equal("Ada@Example.com", result.Email);
        Assert.Equal("Ada Lovelace", persistedUser.Name);
        Assert.Equal("Ada@Example.com", persistedUser.Email);
        Assert.Equal("ADA@EXAMPLE.COM", persistedUser.NormalizedEmail);
        Assert.Equal("hash:secret123", persistedUser.PasswordHash);
        Assert.NotEqual(default, persistedUser.CreatedAtUtc);
        Assert.NotEqual(default, persistedUser.UpdatedAtUtc);
        Assert.Equal("secret123", hasher.LastPassword);
    }

    [Theory]
    [InlineData("", "ada@example.com", "secret123", "secret123", "name")]
    [InlineData("   ", "ada@example.com", "secret123", "secret123", "name")]
    [InlineData("ab", "ada@example.com", "secret123", "secret123", "name")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "ada@example.com", "secret123", "secret123", "name")]
    [InlineData("Ada", "", "secret123", "secret123", "email")]
    [InlineData("Ada", "   ", "secret123", "secret123", "email")]
    [InlineData("Ada", "not-an-email", "secret123", "secret123", "email")]
    [InlineData("Ada", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa@example.com", "secret123", "secret123", "email")]
    [InlineData("Ada", "ada@example.com", "", "", "password")]
    [InlineData("Ada", "ada@example.com", "   ", "   ", "password")]
    [InlineData("Ada", "ada@example.com", "12345", "12345", "password")]
    public async Task HandleAsync_rejects_invalid_field_values(
        string name,
        string email,
        string password,
        string confirmPassword,
        string field)
    {
        var handler = new RegisterUserHandler(new FakeUserRepository(), new FakePasswordHasher());

        var error = await Assert.ThrowsAsync<ValidationException>(() =>
            handler.HandleAsync(
                new RegisterUserCommand(name, email, password, confirmPassword),
                CancellationToken.None));

        Assert.Equal("validation_error", error.Code);
        Assert.Contains(field, error.Errors.Keys);
    }

    [Fact]
    public async Task HandleAsync_aggregates_all_validation_errors_into_one_exception()
    {
        var handler = new RegisterUserHandler(new FakeUserRepository(), new FakePasswordHasher());

        var error = await Assert.ThrowsAsync<ValidationException>(() =>
            handler.HandleAsync(
                new RegisterUserCommand(
                    "  ",
                    "invalid-email",
                    "123",
                    "456"),
                CancellationToken.None));

        Assert.Equal("validation_error", error.Code);
        Assert.Equal(4, error.Errors.Count);
        Assert.Contains("name", error.Errors.Keys);
        Assert.Contains("email", error.Errors.Keys);
        Assert.Contains("password", error.Errors.Keys);
        Assert.Contains("confirmPassword", error.Errors.Keys);
    }

    [Fact]
    public async Task HandleAsync_rejects_mismatched_confirmation()
    {
        var handler = new RegisterUserHandler(new FakeUserRepository(), new FakePasswordHasher());

        var error = await Assert.ThrowsAsync<ValidationException>(() =>
            handler.HandleAsync(
                new RegisterUserCommand(
                    "Ada Lovelace",
                    "ada@example.com",
                    "secret123",
                    "different"),
                CancellationToken.None));

        Assert.Equal("validation_error", error.Code);
        Assert.Contains("confirmPassword", error.Errors.Keys);
    }

    [Fact]
    public async Task HandleAsync_rejects_whitespace_only_confirmation_independently()
    {
        var handler = new RegisterUserHandler(new FakeUserRepository(), new FakePasswordHasher());

        var error = await Assert.ThrowsAsync<ValidationException>(() =>
            handler.HandleAsync(
                new RegisterUserCommand(
                    "Ada Lovelace",
                    "ada@example.com",
                    "      ",
                    "      "),
                CancellationToken.None));

        Assert.Contains("password", error.Errors.Keys);
        Assert.Contains("confirmPassword", error.Errors.Keys);
        Assert.Contains(
            "Password confirmation is required.",
            error.Errors["confirmPassword"]);
    }

    [Fact]
    public async Task HandleAsync_rejects_case_insensitive_duplicate_email()
    {
        var repository = new FakeUserRepository
        {
            ExistingNormalizedEmail = "ADA@EXAMPLE.COM"
        };

        var handler = new RegisterUserHandler(repository, new FakePasswordHasher());

        var error = await Assert.ThrowsAsync<ConflictException>(() =>
            handler.HandleAsync(
                new RegisterUserCommand(
                    "Ada Lovelace",
                    "ada@example.com",
                    "secret123",
                    "secret123"),
                CancellationToken.None));

        Assert.Equal("email_already_registered", error.Code);
        Assert.Empty(repository.Users);
    }

    private sealed class FakeUserRepository : IUserRepository
    {
        public List<User> Users { get; } = [];

        public string? ExistingNormalizedEmail { get; init; }

        public Task<User?> GetByNormalizedEmailAsync(
            string normalizedEmail,
            CancellationToken cancellationToken) =>
            Task.FromResult<User?>(null);

        public Task<User?> GetByIdAsync(
            Guid id,
            CancellationToken cancellationToken) =>
            Task.FromResult<User?>(null);

        public Task<bool> ExistsByNormalizedEmailAsync(
            string normalizedEmail,
            CancellationToken cancellationToken) =>
            Task.FromResult(
                string.Equals(
                    ExistingNormalizedEmail,
                    normalizedEmail,
                    StringComparison.Ordinal));

        public Task AddAsync(User user, CancellationToken cancellationToken)
        {
            Users.Add(user);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(User user, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class FakePasswordHasher : IPasswordHasher
    {
        public string? LastPassword { get; private set; }

        public string Hash(string password)
        {
            LastPassword = password;
            return $"hash:{password}";
        }

        public bool Verify(string password, string passwordHash) => false;
    }
}
