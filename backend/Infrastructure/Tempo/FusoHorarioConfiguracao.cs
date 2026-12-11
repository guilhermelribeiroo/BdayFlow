using Microsoft.Extensions.Configuration;

namespace BdayFlow.Infrastructure.Tempo;

/// <summary>
/// Resolve o fuso horário único da aplicação, compartilhado por API e Worker.
/// Chave atual: <c>FusoHorario:Id</c> (env <c>FUSO_HORARIO_ID</c>). A chave legada
/// <c>Agendador:FusoHorario</c> (env <c>AGENDADOR_FUSO</c>), usada antes só pelo
/// agendador do Worker, continua aceita para não quebrar quem já a configurou.
/// </summary>
public static class FusoHorarioConfiguracao
{
    public const string PadraoId = "America/Sao_Paulo";

    public static TimeZoneInfo Ler(IConfiguration configuration)
    {
        var fusoId = PrimeiroNaoVazio(
            configuration["FusoHorario:Id"],
            configuration["Agendador:FusoHorario"]) ?? PadraoId;

        return Obter(fusoId);
    }

    public static TimeZoneInfo Obter(string fusoId)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(fusoId);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            // Imagens sem tzdata: o Brasil não tem horário de verão desde 2019, então UTC-3 fixo serve.
            if (fusoId == PadraoId)
            {
                return TimeZoneInfo.CreateCustomTimeZone(
                    fusoId, TimeSpan.FromHours(-3), "Brasília", "Brasília");
            }

            throw new InvalidOperationException($"O fuso horário '{fusoId}' não foi encontrado.", ex);
        }
    }

    private static string? PrimeiroNaoVazio(params string?[] valores) =>
        valores.FirstOrDefault(valor => !string.IsNullOrWhiteSpace(valor))?.Trim();
}
