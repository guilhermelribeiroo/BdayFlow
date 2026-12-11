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

internal sealed class ConsumidorEmailsAniversariantes(
    IConfiguration configuration,
    ConfiguracaoWorker configuracaoWorker,
    IRetryDelayPolicy retryDelayPolicy,
    IServiceScopeFactory scopeFactory,
    WorkerHealthState healthState,
    ILogger<ConsumidorEmailsAniversariantes> logger) : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var conexao = await RabbitMqConexoes.CriarConexaoComRetryAsync(
            configuration, FilasAniversariantes.Emails, logger, stoppingToken);
        using var canal = conexao.CreateModel();
        DeclararFilas(canal);
        canal.ConfirmSelect();
        canal.BasicQos(prefetchSize: 0, prefetchCount: 1, global: false);

        var consumidor = new AsyncEventingBasicConsumer(canal);
        consumidor.Received += async (_, entrega) =>
        {
            var correlationId = ObterCorrelationId(entrega);
            using var escopoLog = logger.BeginScope(new Dictionary<string, object?>
            {
                ["CorrelationId"] = correlationId,
                ["Fila"] = FilasAniversariantes.Emails
            });
            using var atividade = IniciarAtividade("rabbitmq.consume emails", correlationId, FilasAniversariantes.Emails);

            EnviarEmailAniversariante? mensagem;
            try
            {
                mensagem = JsonSerializer.Deserialize<EnviarEmailAniversariante>(
                    entrega.Body.Span,
                    JsonOptions);
                if (mensagem is null || mensagem.UsuarioId <= 0 || mensagem.DataReferencia == default)
                    throw new JsonException("A mensagem de e-mail está incompleta.");
            }
            catch (JsonException ex)
            {
                logger.LogError(ex, "Mensagem inválida na fila de e-mails; enviando para dead-letter. CorrelationId={CorrelationId}.", correlationId);
                try
                {
                    MoverParaDeadLetter(canal, entrega, FilasAniversariantes.EmailsDeadLetter, correlationId);
                }
                catch (Exception deadLetterException)
                {
                    logger.LogError(
                        deadLetterException,
                        "Não foi possível mover o e-mail inválido para dead-letter; será reprocessado. CorrelationId={CorrelationId}.",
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
                    .GetRequiredService<ProcessadorEmailAniversariante>();
                var resultado = await processador.ProcessarAsync(
                    mensagem.UsuarioId,
                    mensagem.DataReferencia,
                    stoppingToken);

                if (resultado.Concluido)
                {
                    canal.BasicAck(entrega.DeliveryTag, multiple: false);
                    BdayFlowDiagnostics.EmailsProcessados.Add(1,
                        new KeyValuePair<string, object?>("resultado", resultado.Tentativas == 0 ? "ignorado" : "enviado"));
                    logger.LogInformation(
                        "E-mail de aniversário do usuário {UsuarioId} (Ano={Ano}) concluído ({Resultado}). CorrelationId={CorrelationId}.",
                        mensagem.UsuarioId,
                        mensagem.DataReferencia.Year,
                        resultado.Tentativas == 0 ? "ignorado" : "enviado",
                        correlationId);
                    return;
                }

                if (resultado.Definitivo)
                {
                    MoverParaDeadLetter(canal, entrega, FilasAniversariantes.EmailsDeadLetter, correlationId);
                    BdayFlowDiagnostics.EmailsFalhas.Add(1, new KeyValuePair<string, object?>("definitiva", true));
                    logger.LogError(
                        "E-mail do usuário {UsuarioId} (Ano={Ano}) foi enviado para dead-letter após {Tentativas} tentativas. CorrelationId={CorrelationId}.",
                        mensagem.UsuarioId,
                        mensagem.DataReferencia.Year,
                        resultado.Tentativas,
                        correlationId);
                    return;
                }

                PublicarRetry(canal, mensagem, resultado.Tentativas, correlationId);
                canal.BasicAck(entrega.DeliveryTag, multiple: false);
                BdayFlowDiagnostics.EmailsFalhas.Add(1, new KeyValuePair<string, object?>("definitiva", false));
                logger.LogWarning(
                    "Falha temporária ao enviar e-mail do usuário {UsuarioId} (Ano={Ano}); tentativa {Tentativa} será repetida com atraso. CorrelationId={CorrelationId}.",
                    mensagem.UsuarioId,
                    mensagem.DataReferencia.Year,
                    resultado.Tentativas,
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
                    "Falha ao processar e-mail do usuário {UsuarioId} (Ano={Ano}); mensagem será reprocessada. CorrelationId={CorrelationId}.",
                    mensagem.UsuarioId,
                    mensagem.DataReferencia.Year,
                    correlationId);
                canal.BasicNack(entrega.DeliveryTag, multiple: false, requeue: true);
            }
        };

        canal.BasicConsume(
            queue: FilasAniversariantes.Emails,
            autoAck: false,
            consumer: consumidor);
        healthState.MarcarConsumidorEmailsPronto();

        await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
    }

    private void DeclararFilas(IModel canal)
    {
        canal.QueueDeclare(
            FilasAniversariantes.EmailsDeadLetter,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);
        canal.QueueDeclare(
            FilasAniversariantes.Emails,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);

        for (var tentativa = 1; tentativa < configuracaoWorker.MaxTentativas; tentativa++)
        {
            var atrasoMs = checked((int)retryDelayPolicy.GetDelay(tentativa).TotalMilliseconds);
            canal.QueueDeclare(
                FilasAniversariantes.Retry(tentativa),
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: new Dictionary<string, object>
                {
                    ["x-message-ttl"] = atrasoMs,
                    ["x-dead-letter-exchange"] = string.Empty,
                    ["x-dead-letter-routing-key"] = FilasAniversariantes.Emails
                });
        }
    }

    private void PublicarRetry(
        IModel canal,
        EnviarEmailAniversariante mensagem,
        int tentativa,
        string? correlationId)
    {
        var fila = FilasAniversariantes.Retry(tentativa);
        var propriedades = canal.CreateBasicProperties();
        propriedades.Persistent = true;
        propriedades.ContentType = "application/json";
        if (!string.IsNullOrWhiteSpace(correlationId))
        {
            propriedades.CorrelationId = correlationId;
            propriedades.Headers ??= new Dictionary<string, object>();
            propriedades.Headers["x-correlation-id"] = correlationId;
        }

        canal.BasicPublish(
            exchange: string.Empty,
            routingKey: fila,
            mandatory: true,
            basicProperties: propriedades,
            body: JsonSerializer.SerializeToUtf8Bytes(
                mensagem,
                JsonOptions));
        canal.WaitForConfirmsOrDie(TimeSpan.FromSeconds(5));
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

        // Garante correlation id visível mesmo quando o pai não é W3C (ex.: agendador).
        if (!temPai && !string.IsNullOrWhiteSpace(correlationId))
            atividade?.SetTag("correlation.id", correlationId);

        return atividade;
    }
}
