using Microsoft.Extensions.Configuration;
using Xunit;

namespace BdayFlow.Worker.Tests;

public sealed class ConfiguracaoOutboxTests
{
    [Fact]
    public void Valores_ausentes_usam_os_padroes_da_aplicacao()
    {
        var config = ConfiguracaoOutbox.Ler(Configuracao());

        Assert.Equal(2000, config.IntervaloMs);
        Assert.Equal(50, config.TamanhoLote);
    }

    [Fact]
    public void Valores_em_branco_usam_os_padroes_da_aplicacao()
    {
        // O compose repassa overrides do .env em branco quando nada foi definido.
        var config = ConfiguracaoOutbox.Ler(Configuracao(
            ("Outbox:IntervaloMs", " "),
            ("Outbox:TamanhoLote", "")));

        Assert.Equal(2000, config.IntervaloMs);
        Assert.Equal(50, config.TamanhoLote);
    }

    [Fact]
    public void Valores_validos_sao_respeitados()
    {
        var config = ConfiguracaoOutbox.Ler(Configuracao(
            ("Outbox:IntervaloMs", "250"),
            ("Outbox:TamanhoLote", "10")));

        Assert.Equal(250, config.IntervaloMs);
        Assert.Equal(10, config.TamanhoLote);
    }

    [Theory]
    [InlineData("Outbox:IntervaloMs", "49")]
    [InlineData("Outbox:IntervaloMs", "abc")]
    [InlineData("Outbox:TamanhoLote", "0")]
    [InlineData("Outbox:TamanhoLote", "10001")]
    public void Valores_invalidos_falham_na_inicializacao(string chave, string valor)
    {
        var erro = Assert.Throws<InvalidOperationException>(
            () => ConfiguracaoOutbox.Ler(Configuracao((chave, valor))));

        Assert.Contains(chave, erro.Message);
    }

    private static IConfiguration Configuracao(params (string Chave, string Valor)[] valores) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(valores.ToDictionary(v => v.Chave, v => (string?)v.Valor))
            .Build();
}
