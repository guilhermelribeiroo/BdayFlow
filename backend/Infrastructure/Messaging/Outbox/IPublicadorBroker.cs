namespace BdayFlow.Infrastructure.Messaging.Outbox;

public interface IPublicadorBroker
{
    void PublicarJson(string fila, string filaDeadLetter, ReadOnlyMemory<byte> payload, string? correlationId = null);
}
