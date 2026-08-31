using Microsoft.Net.Http.Headers;

namespace AuthApp.Api.Authentication;

public sealed class SameOriginValidator
{
    public void EnsureSameOrigin(HttpRequest request)
    {
        if (!request.Headers.TryGetValue(HeaderNames.Origin, out var originValues))
        {
            return;
        }

        if (originValues.Count != 1 ||
            !TryParseOrigin(originValues[0], out var origin) ||
            !TryGetRequestOrigin(request, out var requestOrigin) ||
            !OriginsMatch(origin, requestOrigin))
        {
            throw new InvalidOriginException();
        }
    }

    private static bool TryParseOrigin(string? value, out Uri origin)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out origin!) ||
            string.IsNullOrWhiteSpace(origin.Host) ||
            !string.IsNullOrEmpty(origin.UserInfo) ||
            !string.IsNullOrEmpty(origin.Query) ||
            !string.IsNullOrEmpty(origin.Fragment) ||
            !string.Equals(origin.AbsolutePath, "/", StringComparison.Ordinal))
        {
            origin = null!;
            return false;
        }

        return true;
    }

    private static bool TryGetRequestOrigin(HttpRequest request, out Uri origin) =>
        Uri.TryCreate($"{request.Scheme}://{request.Host}", UriKind.Absolute, out origin!);

    private static bool OriginsMatch(Uri origin, Uri requestOrigin) =>
        string.Equals(origin.Scheme, requestOrigin.Scheme, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(origin.Host, requestOrigin.Host, StringComparison.OrdinalIgnoreCase) &&
        origin.Port == requestOrigin.Port;
}
