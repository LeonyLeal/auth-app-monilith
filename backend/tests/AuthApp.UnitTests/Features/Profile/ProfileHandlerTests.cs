using AuthApp.Application.Common.Abstractions.Persistence;
using AuthApp.Application.Common.Abstractions.Security;
using AuthApp.Application.Common.Errors;
using AuthApp.Application.Features.Profile;
using AuthApp.Domain.Users;

namespace AuthApp.UnitTests.Features.Profile;

public sealed class ProfileHandlerTests
{
    [Fact]
    public async Task GetProfile_returns_the_user_id_name_and_email()
    {
        var user = User.Create("Ada Lovelace", "ada@example.com", "ADA@EXAMPLE.COM", "hash");
        var repository = new FakeUserRepository(user);
        var handler = new GetProfileHandler(repository);

        var result = await handler.HandleAsync(user.Id, CancellationToken.None);

        Assert.Equal(new ProfileResult(user.Id, "Ada Lovelace", "ada@example.com"), result);
    }

    [Fact]
    public async Task GetProfile_throws_invalid_session_when_user_is_missing()
    {
        var handler = new GetProfileHandler(new FakeUserRepository());

        var error = await Assert.ThrowsAsync<InvalidSessionException>(() =>
            handler.HandleAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Equal("invalid_session", error.Code);
    }

    [Theory]
    [InlineData("Ad", "ada@example.com", "name")]
    [InlineData("   ", "ada@example.com", "name")]
    [InlineData("Ada Lovelace", "not-an-email", "email")]
    public async Task UpdateProfile_rejects_invalid_name_or_email_without_updating(
        string name,
        string email,
        string field)
    {
        var user = User.Create("Ada Lovelace", "ada@example.com", "ADA@EXAMPLE.COM", "hash");
        var repository = new FakeUserRepository(user);
        var handler = new UpdateProfileHandler(repository, new FakePasswordHasher());

        var error = await Assert.ThrowsAsync<ValidationException>(() =>
            handler.HandleAsync(
                new UpdateProfileCommand(user.Id, name, email, "", "", ""),
                CancellationToken.None));

        Assert.Equal("validation_error", error.Code);
        Assert.Contains(field, error.Errors.Keys);
        Assert.Equal(0, repository.UpdateCalls);
    }

    [Fact]
    public async Task UpdateProfile_rejects_email_longer_than_254_characters_without_updating()
    {
        var user = User.Create("Ada Lovelace", "ada@example.com", "ADA@EXAMPLE.COM", "hash");
        var repository = new FakeUserRepository(user);
        var handler = new UpdateProfileHandler(repository, new FakePasswordHasher());

        var error = await Assert.ThrowsAsync<ValidationException>(() =>
            handler.HandleAsync(
                new UpdateProfileCommand(
                    user.Id,
                    "Ada Lovelace",
                    new string('a', 250) + "@example.com",
                    "",
                    "",
                    ""),
                CancellationToken.None));

        Assert.Equal("validation_error", error.Code);
        Assert.Contains("email", error.Errors.Keys);
        Assert.Equal(0, repository.UpdateCalls);
    }

    [Fact]
    public async Task UpdateProfile_requires_current_password_when_new_password_is_provided()
    {
        var user = User.Create("Ada Lovelace", "ada@example.com", "ADA@EXAMPLE.COM", "hash");
        var repository = new FakeUserRepository(user);
        var handler = new UpdateProfileHandler(repository, new FakePasswordHasher());

        var error = await Assert.ThrowsAsync<ValidationException>(() =>
            handler.HandleAsync(
                new UpdateProfileCommand(
                    user.Id,
                    "Ada Lovelace",
                    "ada@example.com",
                    currentPassword: "",
                    newPassword: "newsecret123",
                    confirmNewPassword: "newsecret123"),
                CancellationToken.None));

        Assert.Equal("validation_error", error.Code);
        Assert.Contains("currentPassword", error.Errors.Keys);
        Assert.Equal(0, repository.UpdateCalls);
    }

    [Fact]
    public async Task UpdateProfile_rejects_whitespace_only_new_password_without_updating()
    {
        var user = User.Create("Ada Lovelace", "ada@example.com", "ADA@EXAMPLE.COM", "hash");
        var repository = new FakeUserRepository(user);
        var handler = new UpdateProfileHandler(repository, new FakePasswordHasher());

        var error = await Assert.ThrowsAsync<ValidationException>(() =>
            handler.HandleAsync(
                new UpdateProfileCommand(
                    user.Id,
                    "Ada Lovelace",
                    "ada@example.com",
                    currentPassword: "secret123",
                    newPassword: "      ",
                    confirmNewPassword: "      "),
                CancellationToken.None));

        Assert.Equal("validation_error", error.Code);
        Assert.Contains("newPassword", error.Errors.Keys);
        Assert.Equal(0, repository.UpdateCalls);
    }

    [Theory]
    [InlineData("secret123", "", "", "newPassword,confirmNewPassword")]
    [InlineData("secret123", "newsecret123", "", "confirmNewPassword")]
    [InlineData("secret123", "", "newsecret123", "newPassword")]
    public async Task UpdateProfile_rejects_incomplete_password_groups_with_missing_field_errors(
        string currentPassword,
        string newPassword,
        string confirmNewPassword,
        string missingFields)
    {
        var user = User.Create("Ada Lovelace", "ada@example.com", "ADA@EXAMPLE.COM", "hash");
        var repository = new FakeUserRepository(user);
        var handler = new UpdateProfileHandler(repository, new FakePasswordHasher());

        var error = await Assert.ThrowsAsync<ValidationException>(() =>
            handler.HandleAsync(
                new UpdateProfileCommand(
                    user.Id,
                    "Ada Lovelace",
                    "ada@example.com",
                    currentPassword,
                    newPassword,
                    confirmNewPassword),
                CancellationToken.None));

        Assert.Equal("validation_error", error.Code);
        foreach (var field in missingFields.Split(','))
        {
            Assert.Contains(field, error.Errors.Keys);
        }

        Assert.Equal(0, repository.UpdateCalls);
    }

    [Fact]
    public async Task UpdateProfile_name_and_email_only_does_not_verify_or_hash_passwords()
    {
        var user = User.Create("Ada Lovelace", "ada@example.com", "ADA@EXAMPLE.COM", "hash");
        var repository = new FakeUserRepository(user);
        var hasher = new FakePasswordHasher();
        var handler = new UpdateProfileHandler(repository, hasher);

        var result = await handler.HandleAsync(
            new UpdateProfileCommand(user.Id, "Ada Byron", "ada.byron@example.com", "", "", ""),
            CancellationToken.None);

        Assert.Equal(new ProfileResult(user.Id, "Ada Byron", "ada.byron@example.com"), result);
        Assert.Equal(0, hasher.VerifyCalls);
        Assert.Equal(0, hasher.HashCalls);
    }

    [Fact]
    public async Task UpdateProfile_valid_password_change_verifies_hashes_and_persists_once()
    {
        var user = User.Create("Ada Lovelace", "ada@example.com", "ADA@EXAMPLE.COM", "hash");
        var repository = new FakeUserRepository(user);
        var hasher = new FakePasswordHasher { VerificationResult = true };
        var handler = new UpdateProfileHandler(repository, hasher);

        await handler.HandleAsync(
            new UpdateProfileCommand(
                user.Id,
                "Ada Lovelace",
                "ada@example.com",
                "secret123",
                "newsecret123",
                "newsecret123"),
            CancellationToken.None);

        Assert.Equal(("secret123", "hash"), hasher.LastVerify);
        Assert.Equal("newsecret123", hasher.LastHash);
        Assert.Equal(1, repository.UpdateCalls);
    }

    [Fact]
    public async Task UpdateProfile_rejects_wrong_current_password_without_updating()
    {
        var user = User.Create("Ada Lovelace", "ada@example.com", "ADA@EXAMPLE.COM", "hash");
        var repository = new FakeUserRepository(user);
        var handler = new UpdateProfileHandler(repository, new FakePasswordHasher());

        var error = await Assert.ThrowsAsync<AuthenticationException>(() =>
            handler.HandleAsync(
                new UpdateProfileCommand(user.Id, "Ada Lovelace", "ada@example.com", "wrong", "newsecret123", "newsecret123"),
                CancellationToken.None));

        Assert.Equal("invalid_credentials", error.Code);
        Assert.Equal(0, repository.UpdateCalls);
    }

    [Fact]
    public async Task UpdateProfile_rejects_duplicate_email_owned_by_another_user_without_updating()
    {
        var user = User.Create("Ada Lovelace", "ada@example.com", "ADA@EXAMPLE.COM", "hash");
        var otherUser = User.Create("Grace Hopper", "grace@example.com", "GRACE@EXAMPLE.COM", "hash");
        var repository = new FakeUserRepository(user) { EmailOwner = otherUser };
        var handler = new UpdateProfileHandler(repository, new FakePasswordHasher());

        var error = await Assert.ThrowsAsync<ConflictException>(() =>
            handler.HandleAsync(
                new UpdateProfileCommand(user.Id, "Ada Lovelace", "grace@example.com", "", "", ""),
                CancellationToken.None));

        Assert.Equal("email_already_registered", error.Code);
        Assert.Equal(0, repository.UpdateCalls);
    }

    private sealed class FakeUserRepository(User? user = null) : IUserRepository
    {
        private readonly User? _user = user;

        public User? EmailOwner { get; init; }

        public int UpdateCalls { get; private set; }

        public Task<User?> GetByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken) =>
            Task.FromResult(EmailOwner is not null && EmailOwner.NormalizedEmail == normalizedEmail ? EmailOwner : null);

        public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(_user?.Id == id ? _user : null);

        public Task<bool> ExistsByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken) =>
            Task.FromResult(false);

        public Task AddAsync(User user, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task UpdateAsync(User user, CancellationToken cancellationToken)
        {
            UpdateCalls++;
            return Task.CompletedTask;
        }
    }

    private sealed class FakePasswordHasher : IPasswordHasher
    {
        public bool VerificationResult { get; init; }

        public int VerifyCalls { get; private set; }

        public int HashCalls { get; private set; }

        public (string Password, string PasswordHash)? LastVerify { get; private set; }

        public string? LastHash { get; private set; }

        public string Hash(string password)
        {
            HashCalls++;
            LastHash = password;
            return $"hash:{password}";
        }

        public bool Verify(string password, string passwordHash)
        {
            VerifyCalls++;
            LastVerify = (password, passwordHash);
            return VerificationResult;
        }
    }
}
