using AuthApp.Domain.Users;

namespace AuthApp.Application.Common.Abstractions.Security;

public sealed record AccessTokenResult(string Token, DateTime ExpiresAtUtc);

public interface IAccessTokenService
{
    AccessTokenResult Create(User user, DateTime nowUtc);
}
