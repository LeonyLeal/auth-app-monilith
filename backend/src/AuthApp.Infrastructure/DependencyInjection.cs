using AuthApp.Application.Common.Abstractions.Persistence;
using AuthApp.Application.Common.Abstractions.Security;
using AuthApp.Infrastructure.Persistence;
using AuthApp.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AuthApp.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");

        services.AddDbContext<AuthDbContext>(
            options => options.UseSqlite(connectionString));
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .Validate(
                options => JwtOptions.IsValid(options, out _),
                "JWT configuration must provide a non-empty issuer and audience, a signing key of at least 32 UTF-8 bytes, and positive expiration values.")
            .ValidateOnStart();
        services.AddScoped<IUserRepository, SqliteUserRepository>();
        services.AddScoped<IPasswordHasher, PlatformPasswordHasher>();
        services.AddSingleton<RefreshTokenGenerator>();
        services.AddSingleton<IAccessTokenService, JwtAccessTokenService>();
        services.AddScoped<IRefreshSessionStore, SqliteRefreshSessionStore>();

        return services;
    }
}
