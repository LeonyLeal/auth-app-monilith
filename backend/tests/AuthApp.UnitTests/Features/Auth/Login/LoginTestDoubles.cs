using AuthApp.Application.Common.Abstractions.Persistence;
using AuthApp.Application.Common.Abstractions.Security;
using AuthApp.Domain.Users;

namespace AuthApp.UnitTests.Features.Auth.Login;

internal sealed class FakeUserRepository : IUserRepository
{
    private readonly User? _user;

    public FakeUserRepository(User? user = null)
    {
        _user = user;
    }

    public string? LastNormalizedEmail { get; private set; }

    public Task<User?> GetByNormalizedEmailAsync(
        string normalizedEmail,
        CancellationToken cancellationToken)
    {
        LastNormalizedEmail = normalizedEmail;
        return Task.FromResult(
            _user is not null &&
            string.Equals(_user.NormalizedEmail, normalizedEmail, StringComparison.Ordinal)
                ? _user
                : null);
    }

    public Task<User?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken) =>
        Task.FromResult(_user?.Id == id ? _user : null);

    public Task<bool> ExistsByNormalizedEmailAsync(
        string normalizedEmail,
        CancellationToken cancellationToken) =>
        Task.FromResult(
            _user is not null &&
            string.Equals(_user.NormalizedEmail, normalizedEmail, StringComparison.Ordinal));

    public Task AddAsync(User user, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public Task UpdateAsync(User user, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}

internal sealed class FakePasswordHasher : IPasswordHasher
{
    private readonly bool _verificationResult;

    public FakePasswordHasher(bool verificationResult)
    {
        _verificationResult = verificationResult;
    }

    public string? LastPassword { get; private set; }

    public string? LastPasswordHash { get; private set; }

    public int VerifyCallCount { get; private set; }

    public string Hash(string password) => $"hash:{password}";

    public bool Verify(string password, string passwordHash)
    {
        LastPassword = password;
        LastPasswordHash = passwordHash;
        VerifyCallCount++;
        return _verificationResult;
    }
}

internal sealed class FakeAccessTokenService : IAccessTokenService
{
    private readonly AccessTokenResult _result;

    public FakeAccessTokenService(AccessTokenResult result)
    {
        _result = result;
    }

    public int CreateCallCount { get; private set; }

    public AccessTokenResult Create(User user, DateTime nowUtc)
    {
        CreateCallCount++;
        return _result;
    }
}

internal sealed class FakeRefreshSessionStore : IRefreshSessionStore
{
    private readonly RefreshSessionCreated _result;

    public FakeRefreshSessionStore(RefreshSessionCreated result)
    {
        _result = result;
    }

    public int CreateCallCount { get; private set; }

    public Task<RefreshSessionCreated> CreateAsync(
        Guid userId,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        CreateCallCount++;
        return Task.FromResult(_result);
    }

    public Task<RefreshSessionRotation?> RotateAsync(
        string rawToken,
        DateTime nowUtc,
        CancellationToken cancellationToken) =>
        Task.FromResult<RefreshSessionRotation?>(null);

    public Task RevokeAsync(
        string rawToken,
        DateTime nowUtc,
        CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public Task RevokeFamilyAsync(
        Guid familyId,
        DateTime nowUtc,
        CancellationToken cancellationToken) =>
        Task.CompletedTask;
}
