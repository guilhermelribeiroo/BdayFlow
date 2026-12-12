using System.Text.Json;
using BdayFlow.Application.Rotinas;
using BdayFlow.Infrastructure.Messaging;
using BdayFlow.Infrastructure.Messaging.Outbox;
using BdayFlow.Infrastructure.Observability;
using BdayFlow.Worker.Health;
using BdayFlow.Worker.Servicos;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace BdayFlow.Worker.Filas;

internal sealed class ConsumidorExecucoesAniversariantes(
    IConfiguration configuration,
    IServiceScopeFactory scopeFactory,
    WorkerHealthState healthState,
    ILogger<ConsumidorExecucoesAniversariantes> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var conexao = await RabbitMqConexoes.CriarConexaoComRetryAsync(
            configuration, FilasAniversariantes.Execucoes, logger, stoppingToken);
        using var canal = conexao.CreateModel();
        var timeoutConfirmacao = RabbitMqConexoes.ObterTimeoutConfirmacao(configuration);
        RabbitMqConexoes.DeclararFila(canal, FilasAniversariantes.ExecucoesDeadLetter);
        RabbitMqConexoes.DeclararFila(canal, FilasAniversariantes.Execucoes);
        canal.ConfirmSelect();
        canal.BasicQos(prefetchSize: 0, prefetchCount: 1, global: false);

        var consumidor = new AsyncEventingBasicConsumer(canal);
        consumidor.Received += async (_, entrega) =>
        {
            var correlationId = ConsumoMensagens.ObterCorrelationId(entrega.BasicProperties);
            using var escopoLog = logger.BeginScope(new Dictionary<string, object?>
            {
                ["CorrelationId"] = correlationId,
                ["Fila"] = FilasAniversariantes.Execucoes
            });
            using var atividade = ConsumoMensagens.IniciarAtividade("rabbitmq.consume execucoes", correlationId, FilasAniversariantes.Execucoes);

            SolicitarExecucaoAniversariantes? mensagem;
            try
            {
                mensagem = JsonSerializer.Deserialize<SolicitarExecucaoAniversariantes>(
                    entrega.Body.Span,
                    SerializacaoMensagem.Padrao);
                if (mensagem is null || mensagem.DataReferencia == default)
                    throw new JsonException("A mensagem de execução está incompleta.");
            }
            catch (JsonException ex)
            {
                logger.LogError(ex, "Mensagem inválida na fila de execuções; enviando para dead-letter. CorrelationId={CorrelationId}.", correlationId);
                try
                {
                    ConsumoMensagens.MoverParaDeadLetter(
                        canal, entrega, FilasAniversariantes.ExecucoesDeadLetter, timeoutConfirmacao, correlationId);
                }
                catch (Exception deadLetterException)
                {
                    logger.LogError(
                        deadLetterException,
                        "Não foi possível mover a execução inválida para dead-letter; será reprocessada. CorrelationId={CorrelationId}.",
                        correlationId);
                    canal.BasicNack(entrega.DeliveryTag, multiple: false, requeue: true);
                }

                return;
            }

            try
            {
                using var escopoCorrelacao = CorrelacaoAtual.AbrirEscopo(correlationId);
                using var scope = scopeFactory.CreateScope();
                var processador = scope.ServiceProvider
                    .GetRequiredService<ProcessadorExecucaoAniversariantes>();
                var total = await processador.PublicarAniversariantesAsync(
                    mensagem.DataReferencia,
                    stoppingToken);

                canal.BasicAck(entrega.DeliveryTag, multiple: false);
                logger.LogInformation(
                    "Execução de {DataReferencia} publicou {Total} mensagens de e-mail. CorrelationId={CorrelationId}.",
                    mensagem.DataReferencia,
                    total,
                    correlationId);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Falha ao processar execução de aniversariantes para {DataReferencia}; mensagem será reprocessada. CorrelationId={CorrelationId}.",
                    mensagem.DataReferencia,
                    correlationId);
                canal.BasicNack(entrega.DeliveryTag, multiple: false, requeue: true);
            }
        };

        canal.BasicConsume(
            queue: FilasAniversariantes.Execucoes,
            autoAck: false,
            consumer: consumidor);
        healthState.MarcarConsumidorExecucoesPronto();

        await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
    }
}
