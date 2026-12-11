using Microsoft.Extensions.Configuration;
using Xunit;

namespace BdayFlow.Worker.Tests;

public class ConfiguracaoWorkerTests
{
    [Fact]
    public void Valores_ausentes_usam_os_padroes_da_aplicacao()
    {
        var config = ConfiguracaoWorker.Ler(Configuracao());

        Assert.Equal(new TimeOnly(8, 0), config.Horario);
        Assert.True(config.ExecutarNaInicializacao);
        Assert.Equal(4, config.MaxTentativas);
    }

    [Fact]
    public void Valores_em_branco_usam_os_padroes_da_aplicacao()
    {
        // O compose repassa overrides do .env em branco quando nada foi definido;
        // o padrão tem uma única fonte: este código.
        var config = ConfiguracaoWorker.Ler(Configuracao(
            ("Agendador:Horario", " "),
            ("Agendador:ExecutarNaInicializacao", ""),
            ("Notificacoes:MaxTentativas", " ")));

        Assert.Equal(new TimeOnly(8, 0), config.Horario);
        Assert.True(config.ExecutarNaInicializacao);
        Assert.Equal(4, config.MaxTentativas);
    }

    [Fact]
    public void Horario_presente_e_invalido_continua_falhando()
    {
        Assert.Throws<InvalidOperationException>(
            () => ConfiguracaoWorker.Ler(Configuracao(("Agendador:Horario", "abc"))));
    }

    private static IConfiguration Configuracao(params (string Chave, string Valor)[] valores) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(valores.ToDictionary(v => v.Chave, v => (string?)v.Valor))
            .Build();
}
