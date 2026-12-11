using BdayFlow.Infrastructure.Messaging.Outbox;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BdayFlow.Worker.Filas;

/// <summary>
/// Lê mensagens pendentes da tabela mensagens_outbox e as entrega ao RabbitMQ
/// com garantia at-least-once e suporte a múltiplas instâncias via SKIP LOCKED.
/// </summary>
internal sealed class RelayOutboxBackgroundService(
    IServiceScopeFactory scopeFactory,
    IOutboxSinalizador sinalizador,
    IConfiguration configuration,
    ILogger<RelayOutboxBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var intervaloMs = configuration.GetValue("Outbox:IntervaloMs", 2000);
        if (intervaloMs < 50)
            intervaloMs = 50;

        var tamanhoLote = configuration.GetValue("Outbox:TamanhoLote", 50);
        if (tamanhoLote < 1)
            tamanhoLote = 50;

        var intervalo = TimeSpan.FromMilliseconds(intervaloMs);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var processador = scope.ServiceProvider.GetRequiredService<ProcessadorOutbox>();
                var resultado = await processador.ProcessarLoteAsync(tamanhoLote, stoppingToken);

                if (resultado.Falhas == 0 && resultado.Publicadas == tamanhoLote)
                    continue;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Erro inesperado ao processar lote pendente da outbox.");
            }

            await sinalizador.AguardarAsync(intervalo, stoppingToken);
        }
    }
}
