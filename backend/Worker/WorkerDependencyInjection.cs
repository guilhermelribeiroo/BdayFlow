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
        services.AddSingleton(ConfiguracaoWorker.Ler(configuration));
        services.AddSingleton(ConfiguracaoOutbox.Ler(configuration));
        services.AddSingleton(SmtpConfiguracao.Ler(configuration));
        // Templates de e-mail quebrados (arquivo/token) devem derrubar a subida, não o envio.
        MensagemAniversario.Validar();
        services.AddSingleton<WorkerHealthState>();
        services.AddHealthChecks()
            .AddCheck<WorkerHealthCheck>("rabbitmq-consumers");
        services.AddSingleton<IRetryDelayPolicy>(new ExponentialRetryDelayPolicy(
            TimeSpan.FromSeconds(ConfiguracaoOpcional.ObterInteiro(
                configuration, "Notificacoes:AtrasoBaseSegundos", padrao: 5, minimo: 1, maximo: 3600))));
        services.AddInfrastructure(configuration);
        services.AddScoped<ProcessadorExecucaoAniversariantes>();
        services.AddScoped<ProcessadorEmailAniversariante>();
        services.AddScoped<IEnviadorEmailAniversario, EnviadorEmailSmtp>();
        var timeoutMailpit = TimeSpan.FromSeconds(ConfiguracaoOpcional.ObterInteiro(
            configuration, "Mailpit:TimeoutSegundos", padrao: 5, minimo: 1, maximo: 300));
        services.AddHttpClient<IConfirmacaoEntregaEmail, MailpitConfirmacaoEntregaEmail>(client =>
        {
            client.Timeout = timeoutMailpit;
        });
        if (incluirAgendador)
            services.AddHostedService<AgendadorAniversariantes>();
        services.AddHostedService<RelayOutboxBackgroundService>();
        services.AddHostedService<ConsumidorExecucoesAniversariantes>();
        services.AddHostedService<ConsumidorEmailsAniversariantes>();

        return services;
    }
}
