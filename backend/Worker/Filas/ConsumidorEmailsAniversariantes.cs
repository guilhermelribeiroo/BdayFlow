using System.Text.Json;
using BdayFlow.Application.Rotinas;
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
        using var conexao = RabbitMqConexoes.Criar(configuration).CreateConnection();
        using var canal = conexao.CreateModel();
        DeclararFilas(canal);
        canal.ConfirmSelect();
        canal.BasicQos(prefetchSize: 0, prefetchCount: 1, global: false);

        var consumidor = new AsyncEventingBasicConsumer(canal);
        consumidor.Received += async (_, entrega) =>
        {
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
                logger.LogError(ex, "Mensagem inválida na fila de e-mails; enviando para dead-letter.");
                try
                {
                    MoverParaDeadLetter(canal, entrega, FilasAniversariantes.EmailsDeadLetter);
                }
                catch (Exception deadLetterException)
                {
                    logger.LogError(
                        deadLetterException,
                        "Não foi possível mover o e-mail inválido para dead-letter; será reprocessado.");
                    canal.BasicNack(entrega.DeliveryTag, multiple: false, requeue: true);
                }

                return;
            }

            try
            {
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
                    logger.LogInformation(
                        "E-mail de aniversário do usuário {UsuarioId} concluído ({Resultado}).",
                        mensagem.UsuarioId,
                        resultado.Tentativas == 0 ? "ignorado" : "enviado");
                    return;
                }

                if (resultado.Definitivo)
                {
                    MoverParaDeadLetter(canal, entrega, FilasAniversariantes.EmailsDeadLetter);
                    logger.LogError(
                        "E-mail do usuário {UsuarioId} foi enviado para dead-letter após {Tentativas} tentativas.",
                        mensagem.UsuarioId,
                        resultado.Tentativas);
                    return;
                }

                PublicarRetry(canal, mensagem, resultado.Tentativas);
                canal.BasicAck(entrega.DeliveryTag, multiple: false);
                logger.LogWarning(
                    "Falha temporária ao enviar e-mail do usuário {UsuarioId}; tentativa {Tentativa} será repetida com atraso.",
                    mensagem.UsuarioId,
                    resultado.Tentativas);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Falha ao processar e-mail do usuário {UsuarioId}; mensagem será reprocessada.",
                    mensagem.UsuarioId);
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
        int tentativa)
    {
        var fila = FilasAniversariantes.Retry(tentativa);
        var propriedades = canal.CreateBasicProperties();
        propriedades.Persistent = true;
        propriedades.ContentType = "application/json";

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
        string filaDeadLetter)
    {
        var propriedades = canal.CreateBasicProperties();
        propriedades.Persistent = true;
        propriedades.ContentType = entrega.BasicProperties.ContentType;
        canal.BasicPublish(
            exchange: string.Empty,
            routingKey: filaDeadLetter,
            mandatory: true,
            basicProperties: propriedades,
            body: entrega.Body);
        canal.WaitForConfirmsOrDie(TimeSpan.FromSeconds(5));
        canal.BasicAck(entrega.DeliveryTag, multiple: false);
    }
}
