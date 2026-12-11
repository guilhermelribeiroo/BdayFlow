namespace BdayFlow.Infrastructure.Tempo;

/// <summary>
/// <see cref="TimeProvider"/> com o fuso configurado da aplicação. O domínio calcula
/// idade e aniversário com <c>GetLocalNow()</c>, então a "data de hoje" é a do fuso
/// configurado — a mesma na API e no Worker — e não a do servidor/container.
/// </summary>
public sealed class RelogioFusoConfiguravel : TimeProvider
{
    public RelogioFusoConfiguravel(TimeZoneInfo fuso) =>
        Fuso = fuso ?? throw new ArgumentNullException(nameof(fuso));

    public TimeZoneInfo Fuso { get; }

    public override TimeZoneInfo LocalTimeZone => Fuso;
}
