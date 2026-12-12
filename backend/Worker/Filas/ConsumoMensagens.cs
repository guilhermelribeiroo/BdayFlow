using System.Diagnostics;
using System.Text;
using BdayFlow.Infrastructure.Messaging;
using BdayFlow.Infrastructure.Observability;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace BdayFlow.Worker.Filas;

/// <summary>
/// Comportamento comum aos consumidores RabbitMQ: leitura do correlation id,
/// abertura da activity de consumo e movimentação para dead-letter.
/// </summary>
internal static class ConsumoMensagens
{
    public static string? ObterCorrelationId(IBasicProperties? props)
    {
        if (!string.IsNullOrWhiteSpace(props?.CorrelationId))
            return props.CorrelationId;

        if (props?.Headers is { } headers
            && headers.TryGetValue(CabecalhosMensagem.CorrelationId, out var valor))
        {
            return valor switch
            {
                byte[] bytes => Encoding.UTF8.GetString(bytes),
                string texto => texto,
                _ => valor?.ToString()
            };
        }

        return null;
    }

    public static Activity? IniciarAtividade(string nome, string? correlationId, string fila)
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

    public static void MoverParaDeadLetter(
        IModel canal,
        BasicDeliverEventArgs entrega,
        string filaDeadLetter,
        TimeSpan timeoutConfirmacao,
        string? correlationId)
    {
        var propriedades = canal.CreateBasicProperties();
        propriedades.Persistent = true;
        propriedades.ContentType = entrega.BasicProperties.ContentType;
        CabecalhosMensagem.AplicarCorrelationId(propriedades, correlationId);
        canal.BasicPublish(
            exchange: string.Empty,
            routingKey: filaDeadLetter,
            mandatory: true,
            basicProperties: propriedades,
            body: entrega.Body);
        canal.WaitForConfirmsOrDie(timeoutConfirmacao);
        canal.BasicAck(entrega.DeliveryTag, multiple: false);
    }
}
