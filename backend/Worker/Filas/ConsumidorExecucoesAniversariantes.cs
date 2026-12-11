using System.Diagnostics;
using System.Text.Json;
using BdayFlow.Application.Rotinas;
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
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var conexao = await RabbitMqConexoes.CriarConexaoComRetryAsync(
            configuration, FilasAniversariantes.Execucoes, logger, stoppingToken);
        using var canal = conexao.CreateModel();
        canal.QueueDeclare(
            FilasAniversariantes.ExecucoesDeadLetter,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);
        canal.QueueDeclare(
            FilasAniversariantes.Execucoes,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);
        canal.ConfirmSelect();
        canal.BasicQos(prefetchSize: 0, prefetchCount: 1, global: false);

        var consumidor = new AsyncEventingBasicConsumer(canal);
        consumidor.Received += async (_, entrega) =>
        {
            var correlationId = ObterCorrelationId(entrega);
            using var escopoLog = logger.BeginScope(new Dictionary<string, object?>
            {
                ["CorrelationId"] = correlationId,
                ["Fila"] = FilasAniversariantes.Execucoes
            });
            using var atividade = IniciarAtividade("rabbitmq.consume execucoes", correlationId, FilasAniversariantes.Execucoes);

            SolicitarExecucaoAniversariantes? mensagem;
            try
            {
                mensagem = JsonSerializer.Deserialize<SolicitarExecucaoAniversariantes>(
                    entrega.Body.Span,
                    JsonOptions);
                if (mensagem is null || mensagem.DataReferencia == default)
                    throw new JsonException("A mensagem de execução está incompleta.");
            }
            catch (JsonException ex)
            {
                logger.LogError(ex, "Mensagem inválida na fila de execuções; enviando para dead-letter. CorrelationId={CorrelationId}.", correlationId);
                try
                {
                    MoverParaDeadLetter(canal, entrega, FilasAniversariantes.ExecucoesDeadLetter, correlationId);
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

    private static void MoverParaDeadLetter(
        IModel canal,
        BasicDeliverEventArgs entrega,
        string filaDeadLetter,
        string? correlationId)
    {
        var propriedades = canal.CreateBasicProperties();
        propriedades.Persistent = true;
        propriedades.ContentType = entrega.BasicProperties.ContentType;
        if (!string.IsNullOrWhiteSpace(correlationId))
        {
            propriedades.CorrelationId = correlationId;
            propriedades.Headers ??= new Dictionary<string, object>();
            propriedades.Headers["x-correlation-id"] = correlationId;
        }
        canal.BasicPublish(
            exchange: string.Empty,
            routingKey: filaDeadLetter,
            mandatory: true,
            basicProperties: propriedades,
            body: entrega.Body);
        canal.WaitForConfirmsOrDie(TimeSpan.FromSeconds(5));
        canal.BasicAck(entrega.DeliveryTag, multiple: false);
    }

    private static string? ObterCorrelationId(BasicDeliverEventArgs entrega)
    {
        var props = entrega.BasicProperties;
        if (!string.IsNullOrWhiteSpace(props?.CorrelationId))
            return props.CorrelationId;

        if (props?.Headers is { } headers && headers.TryGetValue("x-correlation-id", out var valor))
        {
            return valor switch
            {
                byte[] bytes => System.Text.Encoding.UTF8.GetString(bytes),
                string texto => texto,
                _ => valor?.ToString()
            };
        }

        return null;
    }

    private static Activity? IniciarAtividade(string nome, string? correlationId, string fila)
    {
        ActivityContext parent = default;
        var temPai = !string.IsNullOrWhiteSpace(correlationId) &&
                     ActivityContext.TryParse(correlationId, null, out parent);
        var atividade = temPai
            ? BdayFlowDiagnostics.ActivitySource.StartActivity(nome, ActivityKind.Consumer, parent)
            : BdayFlowDiagnostics.ActivitySource.StartActivity(nome, ActivityKind.Consumer);

        if (atividade is not null)
        {
            atividade.SetTag("messaging.system", "rabbitmq");
            atividade.SetTag("messaging.destination", fila);
            if (!string.IsNullOrWhiteSpace(correlationId))
                atividade.SetTag("messaging.correlation_id", correlationId);
        }

        if (!temPai && !string.IsNullOrWhiteSpace(correlationId))
            atividade?.SetTag("correlation.id", correlationId);

        return atividade;
    }
}
