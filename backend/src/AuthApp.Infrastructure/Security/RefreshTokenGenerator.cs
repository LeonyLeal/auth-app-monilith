using System.Security.Cryptography;
using System.Text;

namespace AuthApp.Infrastructure.Security;

public sealed class RefreshTokenGenerator
{
    private const int RandomByteCount = 32;

    public string Generate()
    {
        var bytes = RandomNumberGenerator.GetBytes(RandomByteCount);

        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public static string Hash(string rawToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawToken);

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
    }
}
