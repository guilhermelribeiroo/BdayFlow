using System.Globalization;
using Microsoft.Extensions.Configuration;

namespace BdayFlow.Worker;

internal sealed record ConfiguracaoWorker(
    TimeOnly Horario,
    TimeZoneInfo FusoHorario,
    bool ExecutarNaInicializacao,
    int MaxTentativas)
{
    public static ConfiguracaoWorker Ler(IConfiguration configuration)
    {
        var horarioTexto = configuration["Agendador:Horario"] ?? "08:00";
        if (!TimeOnly.TryParse(horarioTexto, CultureInfo.InvariantCulture, out var horario))
            throw new InvalidOperationException(
                $"O horário do agendador '{horarioTexto}' é inválido. Use HH:mm.");

        var fusoId = configuration["Agendador:FusoHorario"] ?? "America/Sao_Paulo";
        var fuso = ObterFuso(fusoId);

        var executarTexto = configuration["Agendador:ExecutarNaInicializacao"] ?? "false";
        if (!bool.TryParse(executarTexto, out var executarNaInicializacao))
            throw new InvalidOperationException(
                "Agendador:ExecutarNaInicializacao deve ser true ou false.");

        var tentativasTexto = configuration["Notificacoes:MaxTentativas"] ?? "4";
        if (!int.TryParse(tentativasTexto, NumberStyles.None, CultureInfo.InvariantCulture, out var maxTentativas)
            || maxTentativas is < 1 or > 10)
        {
            throw new InvalidOperationException(
                "Notificacoes:MaxTentativas deve estar entre 1 e 10.");
        }

        return new ConfiguracaoWorker(horario, fuso, executarNaInicializacao, maxTentativas);
    }

    private static TimeZoneInfo ObterFuso(string fusoId)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(fusoId);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            if (fusoId == "America/Sao_Paulo")
            {
                return TimeZoneInfo.CreateCustomTimeZone(
                    fusoId, TimeSpan.FromHours(-3), "Brasília", "Brasília");
            }

            throw new InvalidOperationException($"O fuso horário '{fusoId}' não foi encontrado.", ex);
        }
    }
}
