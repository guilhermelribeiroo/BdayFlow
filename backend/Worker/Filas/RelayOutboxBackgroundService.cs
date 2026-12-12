using BdayFlow.Infrastructure.Messaging.Outbox;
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
    ConfiguracaoOutbox configuracao,
    ILogger<RelayOutboxBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var intervalo = TimeSpan.FromMilliseconds(configuracao.IntervaloMs);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var processador = scope.ServiceProvider.GetRequiredService<ProcessadorOutbox>();
                var resultado = await processador.ProcessarLoteAsync(configuracao.TamanhoLote, stoppingToken);

                if (resultado.Falhas == 0 && resultado.Publicadas == configuracao.TamanhoLote)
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
