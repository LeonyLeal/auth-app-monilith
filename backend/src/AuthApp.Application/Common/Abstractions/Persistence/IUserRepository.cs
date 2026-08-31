using AuthApp.Domain.Users;

namespace AuthApp.Application.Common.Abstractions.Persistence;

public interface IUserRepository
{
    Task<User?> GetByNormalizedEmailAsync(
        string normalizedEmail,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    Task<User?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    Task<bool> ExistsByNormalizedEmailAsync(
        string normalizedEmail,
        CancellationToken cancellationToken);

    Task AddAsync(User user, CancellationToken cancellationToken);
}
