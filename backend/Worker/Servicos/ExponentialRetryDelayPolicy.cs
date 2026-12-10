namespace BdayFlow.Worker.Servicos;

internal sealed class ExponentialRetryDelayPolicy : IRetryDelayPolicy
{
    private readonly TimeSpan _atrasoBase;

    public ExponentialRetryDelayPolicy()
        : this(TimeSpan.FromSeconds(5))
    {
    }

    public ExponentialRetryDelayPolicy(TimeSpan atrasoBase)
    {
        if (atrasoBase <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(atrasoBase));

        _atrasoBase = atrasoBase;
    }

    public TimeSpan GetDelay(int tentativa)
    {
        if (tentativa is < 1 or > 10)
            throw new ArgumentOutOfRangeException(nameof(tentativa));

        return TimeSpan.FromTicks(checked(_atrasoBase.Ticks * (1L << (tentativa - 1))));
    }
}
