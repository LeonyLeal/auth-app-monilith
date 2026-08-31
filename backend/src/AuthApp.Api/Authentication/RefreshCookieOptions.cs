using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

namespace AuthApp.Api.Authentication;

public sealed class RefreshCookieOptions
{
    public const string CookieName = "auth_refresh";

    private readonly bool _secure;

    public RefreshCookieOptions(IHostEnvironment environment)
    {
        _secure = !environment.IsDevelopment();
    }

    public CookieOptions Create(DateTime expiresAtUtc) => CreateBaseOptions(expiresAtUtc);

    public CookieOptions CreateDeletion() => CreateBaseOptions(null);

    private CookieOptions CreateBaseOptions(DateTime? expiresAtUtc) =>
        new()
        {
            HttpOnly = true,
            Secure = _secure,
            SameSite = SameSiteMode.Strict,
            Path = "/",
            IsEssential = true,
            Expires = expiresAtUtc
        };
}
