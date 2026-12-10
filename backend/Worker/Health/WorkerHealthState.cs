namespace BdayFlow.Worker.Health;

internal sealed class WorkerHealthState
{
    private int _consumidorExecucoesPronto;
    private int _consumidorEmailsPronto;

    public bool ConsumidoresProntos =>
        Volatile.Read(ref _consumidorExecucoesPronto) == 1
        && Volatile.Read(ref _consumidorEmailsPronto) == 1;

    public void MarcarConsumidorExecucoesPronto() =>
        Interlocked.Exchange(ref _consumidorExecucoesPronto, 1);

    public void MarcarConsumidorEmailsPronto() =>
        Interlocked.Exchange(ref _consumidorEmailsPronto, 1);
}
