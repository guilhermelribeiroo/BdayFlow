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

internal sealed class ConsumidorExecucoesAniversariantes(
    IConfiguration configuration,
    IServiceScopeFactory scopeFactory,
    WorkerHealthState healthState,
    ILogger<ConsumidorExecucoesAniversariantes> logger) : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var conexao = RabbitMqConexoes.Criar(configuration).CreateConnection();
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
                logger.LogError(ex, "Mensagem inválida na fila de execuções; enviando para dead-letter.");
                try
                {
                    MoverParaDeadLetter(canal, entrega, FilasAniversariantes.ExecucoesDeadLetter);
                }
                catch (Exception deadLetterException)
                {
                    logger.LogError(
                        deadLetterException,
                        "Não foi possível mover a execução inválida para dead-letter; será reprocessada.");
                    canal.BasicNack(entrega.DeliveryTag, multiple: false, requeue: true);
                }

                return;
            }

            try
            {
                using var scope = scopeFactory.CreateScope();
                var processador = scope.ServiceProvider
                    .GetRequiredService<ProcessadorExecucaoAniversariantes>();
                var total = await processador.PublicarAniversariantesAsync(
                    mensagem.DataReferencia,
                    stoppingToken);

                canal.BasicAck(entrega.DeliveryTag, multiple: false);
                logger.LogInformation(
                    "Execução de {DataReferencia} publicou {Total} mensagens de e-mail.",
                    mensagem.DataReferencia,
                    total);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Falha ao processar execução de aniversariantes para {DataReferencia}; mensagem será reprocessada.",
                    mensagem.DataReferencia);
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
