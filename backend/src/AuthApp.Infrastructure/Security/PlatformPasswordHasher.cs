using AuthApp.Application.Common.Abstractions.Security;
using Microsoft.AspNetCore.Identity;

namespace AuthApp.Infrastructure.Security;

public sealed class PlatformPasswordHasher : IPasswordHasher
{
    private readonly PasswordHasher<object> _passwordHasher = new();

    public string Hash(string password) =>
        _passwordHasher.HashPassword(new object(), password);

    public bool Verify(string password, string passwordHash) =>
        _passwordHasher.VerifyHashedPassword(
            new object(),
            passwordHash,
            password) is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;
}
