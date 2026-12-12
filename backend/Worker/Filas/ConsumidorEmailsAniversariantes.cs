using System.Globalization;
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

internal sealed class ConsumidorEmailsAniversariantes(
    IConfiguration configuration,
    ConfiguracaoWorker configuracaoWorker,
    IRetryDelayPolicy retryDelayPolicy,
    IServiceScopeFactory scopeFactory,
    WorkerHealthState healthState,
    ILogger<ConsumidorEmailsAniversariantes> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var conexao = await RabbitMqConexoes.CriarConexaoComRetryAsync(
            configuration, FilasAniversariantes.Emails, logger, stoppingToken);
        using var canal = conexao.CreateModel();
        var timeoutConfirmacao = RabbitMqConexoes.ObterTimeoutConfirmacao(configuration);
        DeclararFilas(canal);
        canal.ConfirmSelect();
        canal.BasicQos(prefetchSize: 0, prefetchCount: 1, global: false);

        var consumidor = new AsyncEventingBasicConsumer(canal);
        consumidor.Received += async (_, entrega) =>
        {
            var correlationId = ConsumoMensagens.ObterCorrelationId(entrega.BasicProperties);
            using var escopoLog = logger.BeginScope(new Dictionary<string, object?>
            {
                ["CorrelationId"] = correlationId,
                ["Fila"] = FilasAniversariantes.Emails
            });
            using var atividade = ConsumoMensagens.IniciarAtividade("rabbitmq.consume emails", correlationId, FilasAniversariantes.Emails);

            EnviarEmailAniversariante? mensagem;
            try
            {
                mensagem = JsonSerializer.Deserialize<EnviarEmailAniversariante>(
                    entrega.Body.Span,
                    SerializacaoMensagem.Padrao);
                if (mensagem is null || mensagem.UsuarioId <= 0 || mensagem.DataReferencia == default)
                    throw new JsonException("A mensagem de e-mail está incompleta.");
            }
            catch (JsonException ex)
            {
                logger.LogError(ex, "Mensagem inválida na fila de e-mails; enviando para dead-letter. CorrelationId={CorrelationId}.", correlationId);
                try
                {
                    ConsumoMensagens.MoverParaDeadLetter(
                        canal, entrega, FilasAniversariantes.EmailsDeadLetter, timeoutConfirmacao, correlationId);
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
                    ConsumoMensagens.MoverParaDeadLetter(
                        canal, entrega, FilasAniversariantes.EmailsDeadLetter, timeoutConfirmacao, correlationId);
                    BdayFlowDiagnostics.EmailsFalhas.Add(1, new KeyValuePair<string, object?>("definitiva", true));
                    logger.LogError(
                        "E-mail do usuário {UsuarioId} (Ano={Ano}) foi enviado para dead-letter após {Tentativas} tentativas. CorrelationId={CorrelationId}.",
                        mensagem.UsuarioId,
                        mensagem.DataReferencia.Year,
                        resultado.Tentativas,
                        correlationId);
                    return;
                }

                PublicarRetry(canal, mensagem, resultado.Tentativas, timeoutConfirmacao, correlationId);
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
        RabbitMqConexoes.DeclararFila(canal, FilasAniversariantes.EmailsDeadLetter);
        RabbitMqConexoes.DeclararFila(canal, FilasAniversariantes.Emails);

        for (var tentativa = 1; tentativa < configuracaoWorker.MaxTentativas; tentativa++)
        {
            // O TTL vai por mensagem (Expiration), não nos argumentos da fila: mudar
            // a base do backoff não altera a topologia declarada e não gera
            // PRECONDITION_FAILED contra filas já existentes.
            RabbitMqConexoes.DeclararFila(
                canal,
                FilasAniversariantes.Retry(tentativa),
                arguments: new Dictionary<string, object>
                {
                    ["x-dead-letter-exchange"] = string.Empty,
                    ["x-dead-letter-routing-key"] = FilasAniversariantes.Emails
                });
        }
    }

    private void PublicarRetry(
        IModel canal,
        EnviarEmailAniversariante mensagem,
        int tentativa,
        TimeSpan timeoutConfirmacao,
        string? correlationId)
    {
        var fila = FilasAniversariantes.Retry(tentativa);
        var atrasoMs = checked((int)retryDelayPolicy.GetDelay(tentativa).TotalMilliseconds);
        var propriedades = canal.CreateBasicProperties();
        propriedades.Persistent = true;
        propriedades.ContentType = CabecalhosMensagem.ContentTypeJson;
        propriedades.Expiration = atrasoMs.ToString(CultureInfo.InvariantCulture);
        CabecalhosMensagem.AplicarCorrelationId(propriedades, correlationId);

        canal.BasicPublish(
            exchange: string.Empty,
            routingKey: fila,
            mandatory: true,
            basicProperties: propriedades,
            body: JsonSerializer.SerializeToUtf8Bytes(
                mensagem,
                SerializacaoMensagem.Padrao));
        canal.WaitForConfirmsOrDie(timeoutConfirmacao);
    }
}
