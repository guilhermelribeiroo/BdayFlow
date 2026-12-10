using BdayFlow.Application.Rotinas;
using BdayFlow.Infrastructure.Messaging.Outbox;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BdayFlow.Worker.Agendamento;

internal sealed class AgendadorAniversariantes(
    IServiceScopeFactory scopeFactory,
    ConfiguracaoWorker configuracao,
    TimeProvider relogio,
    ILogger<AgendadorAniversariantes> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (configuracao.ExecutarNaInicializacao)
        {
            logger.LogInformation("Execução inicial da rotina de aniversariantes habilitada.");
            await SolicitarExecucaoAsync("inicial", stoppingToken);
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            var atraso = CalcularAtraso(relogio.GetUtcNow());
            logger.LogInformation(
                "Próxima execução da rotina de aniversariantes em {ProximaExecucaoUtc:O} (UTC).",
                relogio.GetUtcNow().Add(atraso));

            await Task.Delay(atraso, stoppingToken);
            await SolicitarExecucaoAsync("agendada", stoppingToken);
        }
    }

    private async Task SolicitarExecucaoAsync(string origem, CancellationToken cancellationToken)
    {
        var agora = TimeZoneInfo.ConvertTime(relogio.GetUtcNow(), configuracao.FusoHorario);
        var dataReferencia = DateOnly.FromDateTime(agora.DateTime);

        try
        {
            var correlationId = $"agendador:{origem}:{dataReferencia:yyyy-MM-dd}:{Guid.NewGuid():N}";
            using var escopo = CorrelacaoAtual.AbrirEscopo(correlationId);
            using var scope = scopeFactory.CreateScope();
            var publisher = scope.ServiceProvider.GetRequiredService<IExecucaoRotinaPublisher>();
            await publisher.PublicarAsync(dataReferencia, cancellationToken);
            logger.LogInformation(
                "Execução de aniversariantes solicitada para {DataReferencia}. Origem={Origem} CorrelationId={CorrelationId}.",
                dataReferencia,
                origem,
                correlationId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Falha ao solicitar execução de aniversariantes para {DataReferencia}.", dataReferencia);
        }
    }

    internal TimeSpan CalcularAtraso(DateTimeOffset utcAgora)
    {
        var agora = TimeZoneInfo.ConvertTime(utcAgora, configuracao.FusoHorario);
        var proxima = agora.Date.Add(configuracao.Horario.ToTimeSpan());
        if (proxima <= agora.DateTime)
            proxima = proxima.AddDays(1);

        var proximaComDeslocamento = new DateTimeOffset(
            proxima,
            configuracao.FusoHorario.GetUtcOffset(proxima));
        return proximaComDeslocamento - utcAgora;
    }
}
