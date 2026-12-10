namespace BdayFlow.Application.Tests.Support;

/// <summary>Relógio fixo no fuso de Brasília (UTC-3), para testes determinísticos.</summary>
public sealed class RelogioFalso : TimeProvider
{
    private static readonly TimeZoneInfo Brasilia =
        TimeZoneInfo.CreateCustomTimeZone("BRT", TimeSpan.FromHours(-3), "Brasília", "Brasília");

    private readonly DateTimeOffset _agoraUtc;

    public RelogioFalso(DateTimeOffset agoraUtc) => _agoraUtc = agoraUtc;

    public static RelogioFalso EmDataLocal(int ano, int mes, int dia, int hora = 12) =>
        new(new DateTimeOffset(ano, mes, dia, hora, 0, 0, TimeSpan.FromHours(-3)).ToUniversalTime());

    public override DateTimeOffset GetUtcNow() => _agoraUtc;

    public override TimeZoneInfo LocalTimeZone => Brasilia;
}
