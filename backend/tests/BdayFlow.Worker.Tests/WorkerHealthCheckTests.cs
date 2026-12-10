using BdayFlow.Worker.Health;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Xunit;

namespace BdayFlow.Worker.Tests;

public sealed class WorkerHealthCheckTests
{
    [Fact]
    public async Task Fica_saudavel_somente_apos_ambos_consumidores_estarem_prontos()
    {
        var state = new WorkerHealthState();
        var healthCheck = new WorkerHealthCheck(state);

        var antes = await healthCheck.CheckHealthAsync(new HealthCheckContext());
        Assert.Equal(HealthStatus.Unhealthy, antes.Status);

        state.MarcarConsumidorExecucoesPronto();
        var apenasExecucoes = await healthCheck.CheckHealthAsync(new HealthCheckContext());
        Assert.Equal(HealthStatus.Unhealthy, apenasExecucoes.Status);

        state.MarcarConsumidorEmailsPronto();
        var ambosConsumidores = await healthCheck.CheckHealthAsync(new HealthCheckContext());
        Assert.Equal(HealthStatus.Healthy, ambosConsumidores.Status);
    }
}
