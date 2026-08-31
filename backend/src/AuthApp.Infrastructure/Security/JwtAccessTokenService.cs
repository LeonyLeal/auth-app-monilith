using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AuthApp.Application.Common.Abstractions.Security;
using AuthApp.Domain.Users;
using Microsoft.Extensions.Options;

namespace AuthApp.Infrastructure.Security;

public sealed class JwtAccessTokenService : IAccessTokenService
{
    private readonly JwtOptions _options;

    public JwtAccessTokenService(IOptions<JwtOptions> options)
    {
        _options = options.Value;
    }

    public AccessTokenResult Create(User user, DateTime nowUtc)
    {
        var issuedAtUtc = DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc);
        var expiresAtUtc = issuedAtUtc.AddMinutes(_options.ExpirationMinutes);
        var header = EncodeJson(new Dictionary<string, string>
        {
            ["alg"] = "HS256",
            ["typ"] = "JWT"
        });
        var payload = EncodeJson(new Dictionary<string, object>
        {
            ["sub"] = user.Id.ToString(),
            ["iss"] = _options.Issuer,
            ["aud"] = _options.Audience,
            ["iat"] = new DateTimeOffset(issuedAtUtc).ToUnixTimeSeconds(),
            ["exp"] = new DateTimeOffset(expiresAtUtc).ToUnixTimeSeconds()
        });
        var signingInput = $"{header}.{payload}";
        var signature = Base64UrlEncode(HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(_options.SigningKey),
            Encoding.ASCII.GetBytes(signingInput)));

        return new AccessTokenResult($"{signingInput}.{signature}", expiresAtUtc);
    }

    private static string EncodeJson<T>(T value) =>
        Base64UrlEncode(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value)));

    private static string Base64UrlEncode(byte[] value) =>
        Convert.ToBase64String(value)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
}
