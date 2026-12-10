using BdayFlow.Infrastructure;
using BdayFlow.Worker.Agendamento;
using BdayFlow.Worker.Filas;
using BdayFlow.Worker.Health;
using BdayFlow.Worker.Servicos;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BdayFlow.Worker;

internal static class WorkerDependencyInjection
{
    public static IServiceCollection AddBdayFlowWorker(
        this IServiceCollection services,
        IConfiguration configuration,
        bool incluirAgendador = true)
    {
        services.AddSingleton<TimeProvider>(TimeProvider.System);
        services.AddSingleton(ConfiguracaoWorker.Ler(configuration));
        services.AddSingleton<WorkerHealthState>();
        services.AddHealthChecks()
            .AddCheck<WorkerHealthCheck>("rabbitmq-consumers");
        services.AddSingleton<IRetryDelayPolicy, ExponentialRetryDelayPolicy>();
        services.AddInfrastructure(configuration);
        services.AddScoped<ProcessadorExecucaoAniversariantes>();
        services.AddScoped<ProcessadorEmailAniversariante>();
        services.AddScoped<IEnviadorEmailAniversario, EnviadorEmailSmtp>();
        if (incluirAgendador)
            services.AddHostedService<AgendadorAniversariantes>();
        services.AddHostedService<ConsumidorExecucoesAniversariantes>();
        services.AddHostedService<ConsumidorEmailsAniversariantes>();

        return services;
    }
}
