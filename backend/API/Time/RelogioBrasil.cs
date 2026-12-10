namespace BdayFlow.API.Time;

/// <summary>
/// <see cref="TimeProvider"/> com o fuso de Brasília. O domínio calcula idade e aniversário
/// com <c>GetLocalNow()</c>, então a "data de hoje" é a do Brasil e não a do servidor.
/// </summary>
public sealed class RelogioBrasil : TimeProvider
{
    private static readonly TimeZoneInfo Fuso = ObterFuso();

    public override TimeZoneInfo LocalTimeZone => Fuso;

    private static TimeZoneInfo ObterFuso()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            // Imagens sem tzdata: o Brasil não tem horário de verão desde 2019, então UTC-3 fixo serve.
            return TimeZoneInfo.CreateCustomTimeZone(
                "America/Sao_Paulo", TimeSpan.FromHours(-3), "Brasília", "Brasília");
        }
    }
}
