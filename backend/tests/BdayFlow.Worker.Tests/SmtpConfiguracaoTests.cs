using BdayFlow.Worker;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace BdayFlow.Worker.Tests;

public sealed class SmtpConfiguracaoTests
{
    [Fact]
    public void Ler_aceita_configuracao_minima_de_desenvolvimento()
    {
        var smtp = SmtpConfiguracao.Ler(CriarConfiguracao(ValoresValidos()));

        Assert.Equal("mailpit", smtp.Host);
        Assert.Equal(1025, smtp.Porta);
        Assert.Equal("parabens@bdayflow.local", smtp.Remetente);
        Assert.False(smtp.HabilitarSsl);
        Assert.Null(smtp.Usuario);
        Assert.Null(smtp.Senha);
    }

    [Fact]
    public void Ler_aceita_ssl_e_credenciais_do_provedor()
    {
        var valores = ValoresValidos();
        valores["Smtp:EnableSsl"] = "true";
        valores["Smtp:Username"] = "usuario";
        valores["Smtp:Password"] = "senha";

        var smtp = SmtpConfiguracao.Ler(CriarConfiguracao(valores));

        Assert.True(smtp.HabilitarSsl);
        Assert.Equal("usuario", smtp.Usuario);
        Assert.Equal("senha", smtp.Senha);
    }

    [Fact]
    public void Dominio_do_message_id_vem_do_remetente_configurado()
    {
        var valores = ValoresValidos();
        valores["Smtp:Remetente"] = "aniversarios@exemplo.com";

        var smtp = SmtpConfiguracao.Ler(CriarConfiguracao(valores));

        Assert.Equal("exemplo.com", smtp.DominioDoRemetente);
    }

    [Theory]
    [InlineData("Smtp:Host")]
    [InlineData("Smtp:Port")]
    [InlineData("Smtp:Remetente")]
    public void Ler_falha_quando_configuracao_obrigatoria_esta_ausente(string chaveAusente)
    {
        var valores = ValoresValidos();
        valores.Remove(chaveAusente);

        var erro = Assert.Throws<InvalidOperationException>(
            () => SmtpConfiguracao.Ler(CriarConfiguracao(valores)));

        Assert.Contains(chaveAusente, erro.Message);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("65536")]
    [InlineData("abc")]
    public void Ler_falha_quando_porta_e_invalida(string porta)
    {
        var valores = ValoresValidos();
        valores["Smtp:Port"] = porta;

        var erro = Assert.Throws<InvalidOperationException>(
            () => SmtpConfiguracao.Ler(CriarConfiguracao(valores)));

        Assert.Contains("porta SMTP", erro.Message);
    }

    [Fact]
    public void Ler_falha_quando_enable_ssl_nao_e_booleano()
    {
        var valores = ValoresValidos();
        valores["Smtp:EnableSsl"] = "talvez";

        var erro = Assert.Throws<InvalidOperationException>(
            () => SmtpConfiguracao.Ler(CriarConfiguracao(valores)));

        Assert.Equal("Smtp:EnableSsl deve ser true ou false.", erro.Message);
    }

    [Theory]
    [InlineData("usuario", null)]
    [InlineData(null, "senha")]
    public void Ler_falha_quando_credenciais_estao_incompletas(string? usuario, string? senha)
    {
        var valores = ValoresValidos();
        if (usuario is not null)
            valores["Smtp:Username"] = usuario;
        if (senha is not null)
            valores["Smtp:Password"] = senha;

        var erro = Assert.Throws<InvalidOperationException>(
            () => SmtpConfiguracao.Ler(CriarConfiguracao(valores)));

        Assert.Contains("devem ser informados juntos", erro.Message);
    }

    [Fact]
    public void Ler_trata_credenciais_em_branco_como_ausentes()
    {
        var valores = ValoresValidos();
        valores["Smtp:Username"] = "   ";
        valores["Smtp:Password"] = "   ";

        var smtp = SmtpConfiguracao.Ler(CriarConfiguracao(valores));

        Assert.Null(smtp.Usuario);
        Assert.Null(smtp.Senha);
    }

    [Fact]
    public void Ler_falha_quando_remetente_e_invalido()
    {
        var valores = ValoresValidos();
        valores["Smtp:Remetente"] = "remetente-invalido";

        var erro = Assert.Throws<InvalidOperationException>(
            () => SmtpConfiguracao.Ler(CriarConfiguracao(valores)));

        Assert.Contains("remetente SMTP", erro.Message);
    }

    [Fact]
    public void Ler_usa_timeout_de_envio_padrao_de_15s()
    {
        var smtp = SmtpConfiguracao.Ler(CriarConfiguracao(ValoresValidos()));

        Assert.Equal(TimeSpan.FromSeconds(15), smtp.TimeoutEnvio);
    }

    [Fact]
    public void Ler_respeita_timeout_de_envio_configurado()
    {
        var valores = ValoresValidos();
        valores["Smtp:TimeoutSegundos"] = "30";

        var smtp = SmtpConfiguracao.Ler(CriarConfiguracao(valores));

        Assert.Equal(TimeSpan.FromSeconds(30), smtp.TimeoutEnvio);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("601")]
    [InlineData("abc")]
    public void Ler_falha_quando_timeout_de_envio_e_invalido(string timeout)
    {
        var valores = ValoresValidos();
        valores["Smtp:TimeoutSegundos"] = timeout;

        var erro = Assert.Throws<InvalidOperationException>(
            () => SmtpConfiguracao.Ler(CriarConfiguracao(valores)));

        Assert.Contains("Smtp:TimeoutSegundos", erro.Message);
    }

    private static Dictionary<string, string?> ValoresValidos() => new()
    {
        ["Smtp:Host"] = "mailpit",
        ["Smtp:Port"] = "1025",
        ["Smtp:Remetente"] = "parabens@bdayflow.local"
    };

    private static IConfiguration CriarConfiguracao(Dictionary<string, string?> valores) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(valores)
            .Build();
}
