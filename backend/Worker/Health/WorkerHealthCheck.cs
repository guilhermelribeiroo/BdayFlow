using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace BdayFlow.Worker.Health;

internal sealed class WorkerHealthCheck(WorkerHealthState healthState) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var result = healthState.ConsumidoresProntos
            ? HealthCheckResult.Healthy("Os consumidores RabbitMQ estão prontos.")
            : HealthCheckResult.Unhealthy("Os consumidores RabbitMQ ainda não estão prontos.");

        return Task.FromResult(result);
    }
}
