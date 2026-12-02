using WebApi.Application.Abstractions.Persistence;
using WebApi.Infrastructure.Health;
using WebApi.Infrastructure.Persistence;
using WebApi.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace WebApi.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "Database";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"No se configuró la cadena de conexión 'ConnectionStrings:{ConnectionStringName}' " +
                $"(variable de entorno ConnectionStrings__{ConnectionStringName}).");
        }

        services.AddDbContext<GpsDbContext>(options => options.UseSqlite(connectionString));

        services.AddScoped<ICoordinateRepository, CoordinateRepository>();
        services.AddScoped<ICoordinateReadRepository, CoordinateReadRepository>();
        services.AddScoped<IRouteRepository, RouteRepository>();
        services.AddScoped<IUserRepository, UserRepository>();

        services.AddHealthChecks()
            .AddDbContextCheck<GpsDbContext>("database");

        const string intervalKey = "HealthChecks:IntervalSeconds";
        const int maxIntervalSeconds = (int)((uint.MaxValue - 1) / 1000);
        var intervalSeconds = configuration.GetValue(intervalKey, defaultValue: 10);
        if (intervalSeconds < 1 || intervalSeconds > maxIntervalSeconds)
        {
            throw new InvalidOperationException($"'{intervalKey}' debe estar entre 1 y {maxIntervalSeconds} segundos.");
        }

        services.Configure<HealthCheckPublisherOptions>(options =>
        {
            options.Delay = TimeSpan.Zero;
            options.Period = TimeSpan.FromSeconds(intervalSeconds);
        });
        services.AddSingleton<IHealthCheckPublisher, HealthCheckLogPublisher>();

        return services;
    }
}
