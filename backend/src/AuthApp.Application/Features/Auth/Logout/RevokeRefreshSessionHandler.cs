using AuthApp.Application.Common.Abstractions.Security;

namespace AuthApp.Application.Features.Auth.Logout;

public sealed class RevokeRefreshSessionHandler
{
    private readonly IRefreshSessionStore _refreshSessionStore;

    public RevokeRefreshSessionHandler(IRefreshSessionStore refreshSessionStore)
    {
        _refreshSessionStore = refreshSessionStore;
    }

    public Task HandleAsync(string? rawToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return Task.CompletedTask;
        }

        return _refreshSessionStore.RevokeAsync(rawToken, DateTime.UtcNow, cancellationToken);
    }
}
