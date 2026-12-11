using BdayFlow.Infrastructure.Tempo;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace BdayFlow.API.Tests;

public class RelogioFusoConfiguravelTests
{
    [Fact]
    public void Data_local_usa_o_fuso_de_brasilia_por_padrao()
    {
        var relogio = new RelogioFusoConfiguravel(FusoHorarioConfiguracao.Ler(ConfiguracaoVazia()));

        var utc = new DateTimeOffset(2026, 12, 8, 1, 0, 0, TimeSpan.Zero);
        var local = TimeZoneInfo.ConvertTime(utc, relogio.LocalTimeZone);

        // 01h UTC do dia 08 ainda é 22h do dia 07 no Brasil.
        Assert.Equal(7, local.Day);
        Assert.Equal(22, local.Hour);
        Assert.Equal(TimeSpan.FromHours(-3), local.Offset);
    }

    [Fact]
    public void Fuso_configurado_pela_chave_atual_tem_preferencia()
    {
        var fuso = FusoHorarioConfiguracao.Ler(Configuracao(
            ("FusoHorario:Id", "UTC"),
            ("Agendador:FusoHorario", "America/Sao_Paulo")));

        Assert.Equal("UTC", fuso.Id);
    }

    [Fact]
    public void Chave_legada_do_agendador_continua_aceita()
    {
        var fuso = FusoHorarioConfiguracao.Ler(Configuracao(
            ("Agendador:FusoHorario", "UTC")));

        Assert.Equal("UTC", fuso.Id);
    }

    [Fact]
    public void Chave_atual_em_branco_cai_para_a_legada()
    {
        // O compose repassa FusoHorario__Id em branco quando nenhum override foi definido.
        var fuso = FusoHorarioConfiguracao.Ler(Configuracao(
            ("FusoHorario:Id", " "),
            ("Agendador:FusoHorario", "UTC")));

        Assert.Equal("UTC", fuso.Id);
    }

    [Fact]
    public void Fuso_desconhecido_falha_na_inicializacao()
    {
        var ex = Assert.Throws<InvalidOperationException>(
            () => FusoHorarioConfiguracao.Obter("Fuso/Inexistente"));

        Assert.Contains("Fuso/Inexistente", ex.Message);
    }

    private static IConfiguration ConfiguracaoVazia() => Configuracao();

    private static IConfiguration Configuracao(params (string Chave, string Valor)[] valores) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(valores.ToDictionary(v => v.Chave, v => (string?)v.Valor))
            .Build();
}
