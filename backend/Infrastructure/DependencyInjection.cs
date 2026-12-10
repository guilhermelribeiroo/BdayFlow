using BdayFlow.Application.Abstractions;
using BdayFlow.Application.Notificacoes;
using BdayFlow.Application.Rotinas;
using BdayFlow.Application.Usuarios;
using BdayFlow.Infrastructure.Messaging;
using BdayFlow.Infrastructure.Persistence;
using BdayFlow.Infrastructure.Persistence.Repositories;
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

        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseNpgsql(connectionString));

        services.AddScoped<IUsuarioRepository, UsuarioRepository>();
        services.AddScoped<INotificacaoRepository, NotificacaoRepository>();
        services.AddScoped<IUnitOfWork, UnidadeDeTrabalho>();
        services.AddSingleton<RabbitMqExecucaoRotinaPublisher>(_ =>
            new RabbitMqExecucaoRotinaPublisher(configuration));
        services.AddSingleton<IExecucaoRotinaPublisher>(
            provider => provider.GetRequiredService<RabbitMqExecucaoRotinaPublisher>());
        services.AddSingleton<IEmailAniversariantePublisher>(
            provider => provider.GetRequiredService<RabbitMqExecucaoRotinaPublisher>());

        return services;
    }
}
