using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace WebApi.Infrastructure.Health;

internal sealed class HealthCheckLogPublisher(ILogger<HealthCheckLogPublisher> logger) : IHealthCheckPublisher
{
    public Task PublishAsync(HealthReport report, CancellationToken cancellationToken)
    {
        var level = report.Status switch
        {
            HealthStatus.Healthy => LogLevel.Information,
            HealthStatus.Degraded => LogLevel.Warning,
            _ => LogLevel.Error,
        };

        var checks = report.Entries.ToDictionary(
            entry => entry.Key,
            entry => new
            {
                Status = entry.Value.Status.ToString(),
                DurationMs = entry.Value.Duration.TotalMilliseconds,
            });

        logger.Log(level, "Chequeo de salud {HealthStatus} en {HealthDurationMs} ms. Resultados {@HealthChecks}",
            report.Status.ToString(), report.TotalDuration.TotalMilliseconds, checks);

        return Task.CompletedTask;
    }
}
