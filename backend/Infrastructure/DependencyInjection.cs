using BdayFlow.Application.Abstractions;
using BdayFlow.Application.Notificacoes;
using BdayFlow.Application.Rotinas;
using BdayFlow.Application.Usuarios;
using BdayFlow.Infrastructure.Messaging;
using BdayFlow.Infrastructure.Messaging.Outbox;
using BdayFlow.Infrastructure.Persistence;
using BdayFlow.Infrastructure.Persistence.Repositories;
using BdayFlow.Infrastructure.Tempo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BdayFlow.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // A connection string vem de configuração/variável de ambiente (ConnectionStrings__Default),
        // nunca fixa no código.
        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException(
                "A connection string 'ConnectionStrings:Default' não foi configurada.");

        // Fuso único (FusoHorario:Id) para API e Worker: idade, "hoje" e agendamento
        // usam a mesma data local, independente do fuso do servidor/container.
        services.AddSingleton<TimeProvider>(
            new RelogioFusoConfiguravel(FusoHorarioConfiguracao.Ler(configuration)));

        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseNpgsql(connectionString));

        services.AddScoped<IUsuarioRepository, UsuarioRepository>();
        services.AddScoped<INotificacaoRepository, NotificacaoRepository>();
        services.AddScoped<IUnitOfWork, UnidadeDeTrabalho>();
        services.AddSingleton<IOutboxSinalizador, OutboxSinalizador>();
        services.AddSingleton<IPublicadorBroker, RabbitMqBrokerPublisher>();
        services.AddScoped<OutboxPublisher>();
        services.AddScoped<IExecucaoRotinaPublisher>(
            provider => provider.GetRequiredService<OutboxPublisher>());
        services.AddScoped<IEmailAniversariantePublisher>(
            provider => provider.GetRequiredService<OutboxPublisher>());
        services.AddScoped<ProcessadorOutbox>();

        return services;
    }
}
