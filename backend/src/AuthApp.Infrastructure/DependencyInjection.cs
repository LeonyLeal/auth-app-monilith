using AuthApp.Application.Common.Abstractions.Persistence;
using AuthApp.Application.Common.Abstractions.Security;
using AuthApp.Infrastructure.Persistence;
using AuthApp.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace AuthApp.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");

        services.AddDbContext<AuthDbContext>(
            options => options.UseSqlite(connectionString));
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .Validate(
                options => JwtOptions.IsValid(options, environment.IsDevelopment(), out _),
                "JWT configuration must provide a non-empty issuer and audience, a valid environment-appropriate signing key, and positive expiration values.")
            .ValidateOnStart();
        services.AddScoped<IUserRepository, SqliteUserRepository>();
        services.AddScoped<IPasswordHasher, PlatformPasswordHasher>();
        services.AddSingleton<RefreshTokenGenerator>();
        services.AddSingleton<IAccessTokenService, JwtAccessTokenService>();
        services.AddScoped<IRefreshSessionStore, SqliteRefreshSessionStore>();

        return services;
    }
}
