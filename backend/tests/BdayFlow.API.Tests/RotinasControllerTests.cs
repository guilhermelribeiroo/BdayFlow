using BdayFlow.API.Controllers;
using BdayFlow.Application.Rotinas;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BdayFlow.API.Tests;

public class RotinasControllerTests
{
    [Fact]
    public async Task Executar_publica_a_data_solicitada_e_responde_202()
    {
        var fila = new FilaFalsa();
        var controller = new RotinasController(fila, new RelogioFixo());
        var data = new DateOnly(2026, 2, 28);

        var resultado = await controller.Executar(
            new ExecutarRotinaRequest(data), CancellationToken.None);

        Assert.IsType<AcceptedResult>(resultado);
        Assert.Equal(data, fila.DataPublicada);
    }

    [Fact]
    public async Task Executar_sem_data_publica_a_data_local_de_hoje()
    {
        var fila = new FilaFalsa();
        var controller = new RotinasController(fila, new RelogioFixo());

        await controller.Executar(null, CancellationToken.None);

        Assert.Equal(new DateOnly(2026, 12, 7), fila.DataPublicada);
    }

    private sealed class FilaFalsa : IExecucaoRotinaPublisher
    {
        public DateOnly? DataPublicada { get; private set; }

        public Task PublicarAsync(
            DateOnly dataReferencia,
            CancellationToken cancellationToken = default)
        {
            DataPublicada = dataReferencia;
            return Task.CompletedTask;
        }
    }

    private sealed class RelogioFixo : TimeProvider
    {
        private static readonly TimeZoneInfo FusoBrasil =
            TimeZoneInfo.CreateCustomTimeZone(
                "America/Sao_Paulo", TimeSpan.FromHours(-3), "Brasília", "Brasília");

        public override DateTimeOffset GetUtcNow() =>
            new(2026, 12, 8, 1, 0, 0, TimeSpan.Zero);

        public override TimeZoneInfo LocalTimeZone => FusoBrasil;
    }
}
