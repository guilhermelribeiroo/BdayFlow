using RabbitMQ.Client;

namespace BdayFlow.Infrastructure.Messaging;

/// <summary>
/// Contrato único de propriedades das mensagens: header de correlação e content-type JSON,
/// aplicados igual pelo publisher (relay/outbox) e pelos consumidores (retry/dead-letter).
/// </summary>
public static class CabecalhosMensagem
{
    public const string CorrelationId = "x-correlation-id";
    public const string ContentTypeJson = "application/json";

    public static void AplicarCorrelationId(IBasicProperties propriedades, string? correlationId)
    {
        if (string.IsNullOrWhiteSpace(correlationId))
            return;

        propriedades.CorrelationId = correlationId;
        propriedades.Headers ??= new Dictionary<string, object>();
        propriedades.Headers[CorrelationId] = correlationId;
    }
}
