using System.Text;

namespace AuthApp.Infrastructure.Security;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; init; } = string.Empty;

    public string Audience { get; init; } = string.Empty;

    /// <summary>
    /// HMAC signing keys must contain at least 32 UTF-8 bytes.
    /// </summary>
    public string SigningKey { get; init; } = string.Empty;

    public int ExpirationMinutes { get; init; }

    public int RefreshExpirationDays { get; init; }

    public static bool IsValid(JwtOptions options, out string? failure)
    {
        if (string.IsNullOrWhiteSpace(options.Issuer))
        {
            failure = "Jwt:Issuer is required.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(options.Audience))
        {
            failure = "Jwt:Audience is required.";
            return false;
        }

        if (Encoding.UTF8.GetByteCount(options.SigningKey) < 32)
        {
            failure = "Jwt:SigningKey must contain at least 32 UTF-8 bytes.";
            return false;
        }

        if (options.ExpirationMinutes <= 0)
        {
            failure = "Jwt:ExpirationMinutes must be positive.";
            return false;
        }

        if (options.RefreshExpirationDays <= 0)
        {
            failure = "Jwt:RefreshExpirationDays must be positive.";
            return false;
        }

        failure = null;
        return true;
    }
}
