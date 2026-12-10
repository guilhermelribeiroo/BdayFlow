using System.Threading.Channels;

namespace BdayFlow.Infrastructure.Messaging.Outbox;

/// <summary>
/// Sinaliza em memória (no Worker) que novas mensagens foram gravadas na outbox,
/// evitando esperar o intervalo de polling quando publicadas no mesmo processo.
/// </summary>
public interface IOutboxSinalizador
{
    void Sinalizar();
    ValueTask AguardarAsync(TimeSpan timeout, CancellationToken cancellationToken);
}

internal sealed class OutboxSinalizador : IOutboxSinalizador
{
    private readonly Channel<bool> _canal = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1)
        {
            FullMode = BoundedChannelFullMode.DropWrite
        });

    public void Sinalizar() => _canal.Writer.TryWrite(true);

    public async ValueTask AguardarAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(timeout);

        try
        {
            await _canal.Reader.ReadAsync(cts.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Timeout do polling atingido normalmente; segue para verificar o banco.
        }
    }
}
