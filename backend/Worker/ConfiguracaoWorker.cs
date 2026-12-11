using System.Globalization;
using Microsoft.Extensions.Configuration;

namespace BdayFlow.Worker;

internal sealed record ConfiguracaoWorker(
    TimeOnly Horario,
    bool ExecutarNaInicializacao,
    int MaxTentativas)
{
    public static ConfiguracaoWorker Ler(IConfiguration configuration)
    {
        var horarioTexto = ObterTexto(configuration, "Agendador:Horario", "08:00");
        if (!TimeOnly.TryParse(horarioTexto, CultureInfo.InvariantCulture, out var horario))
            throw new InvalidOperationException(
                $"O horário do agendador '{horarioTexto}' é inválido. Use HH:mm.");

        var executarTexto = ObterTexto(configuration, "Agendador:ExecutarNaInicializacao", "true");
        if (!bool.TryParse(executarTexto, out var executarNaInicializacao))
            throw new InvalidOperationException(
                "Agendador:ExecutarNaInicializacao deve ser true ou false.");

        var tentativasTexto = ObterTexto(configuration, "Notificacoes:MaxTentativas", "4");
        if (!int.TryParse(tentativasTexto, NumberStyles.None, CultureInfo.InvariantCulture, out var maxTentativas)
            || maxTentativas is < 1 or > 10)
        {
            throw new InvalidOperationException(
                "Notificacoes:MaxTentativas deve estar entre 1 e 10.");
        }

        return new ConfiguracaoWorker(horario, executarNaInicializacao, maxTentativas);
    }

    // Valor ausente/em branco (ex.: repasse vazio do compose) usa o padrão da aplicação.
    private static string ObterTexto(IConfiguration configuration, string chave, string padrao)
    {
        var valor = configuration[chave];
        return string.IsNullOrWhiteSpace(valor) ? padrao : valor.Trim();
    }
}
