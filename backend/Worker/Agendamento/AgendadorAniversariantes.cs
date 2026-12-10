using BdayFlow.Application.Rotinas;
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
        DateOnly? ultimaExecucao = null;

        if (configuracao.ExecutarNaInicializacao)
            ultimaExecucao = await SolicitarExecucaoAsync(stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            var agoraLocal = TimeZoneInfo.ConvertTime(relogio.GetUtcNow(), configuracao.FusoHorario);
            var hoje = DateOnly.FromDateTime(agoraLocal.DateTime);

            if (agoraLocal.TimeOfDay >= configuracao.Horario.ToTimeSpan()
                && ultimaExecucao != hoje)
            {
                ultimaExecucao = await SolicitarExecucaoAsync(stoppingToken)
                    ?? ultimaExecucao;
            }

            await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
        }
    }

    private async Task<DateOnly?> SolicitarExecucaoAsync(CancellationToken cancellationToken)
    {
        var agoraLocal = TimeZoneInfo.ConvertTime(relogio.GetUtcNow(), configuracao.FusoHorario);
        var dataReferencia = DateOnly.FromDateTime(agoraLocal.DateTime);

        try
        {
            using var scope = scopeFactory.CreateScope();
            var publisher = scope.ServiceProvider.GetRequiredService<IExecucaoRotinaPublisher>();
            await publisher.PublicarAsync(dataReferencia, cancellationToken);
            logger.LogInformation(
                "Execução de aniversariantes solicitada para {DataReferencia}.",
                dataReferencia);
            return dataReferencia;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Não foi possível solicitar a execução de aniversariantes para {DataReferencia}.",
                dataReferencia);
            return null;
        }
    }
}
