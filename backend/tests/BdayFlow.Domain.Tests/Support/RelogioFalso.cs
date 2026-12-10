namespace BdayFlow.Domain.Tests.Support;

/// <summary>
/// Relógio controlado pelo teste. O fuso local é fixo em UTC-3 (horário de Brasília),
/// o que mantém os testes determinísticos em qualquer máquina.
/// </summary>
public sealed class RelogioFalso : TimeProvider
{
    private static readonly TimeZoneInfo Brasilia =
        TimeZoneInfo.CreateCustomTimeZone("BRT", TimeSpan.FromHours(-3), "Brasília", "Brasília");

    private readonly DateTimeOffset _agoraUtc;

    public RelogioFalso(DateTimeOffset agoraUtc) => _agoraUtc = agoraUtc;

    /// <summary>Cria um relógio cuja data local (Brasília) é a informada, ao meio-dia.</summary>
    public static RelogioFalso EmDataLocal(int ano, int mes, int dia, int hora = 12)
    {
        var local = new DateTimeOffset(ano, mes, dia, hora, 0, 0, TimeSpan.FromHours(-3));
        return new RelogioFalso(local.ToUniversalTime());
    }

    public override DateTimeOffset GetUtcNow() => _agoraUtc;

    public override TimeZoneInfo LocalTimeZone => Brasilia;
}
