using BdayFlow.Domain.Entities;
using BdayFlow.Domain.Enums;
using BdayFlow.Infrastructure.Messaging;
using BdayFlow.Worker.Servicos;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace BdayFlow.Worker.Tests;

public sealed class MensagemAniversarioTests
{
    [Fact]
    public void Template_html_e_texto_incluem_nome_idade_e_data()
    {
        var usuario = CriarUsuario("Ana <Maria>", new DateOnly(1996, 5, 10));
        var dataReferencia = new DateOnly(2026, 5, 10);

        var texto = MensagemAniversario.Texto(usuario, dataReferencia);
        var html = MensagemAniversario.Html(usuario, dataReferencia);

        Assert.Contains("Ana <Maria>", texto);
        Assert.Contains("30 anos", texto);
        Assert.Contains("10/05/2026", texto);

        Assert.Contains("Ana &lt;Maria&gt;", html);
        Assert.Contains("30 anos", html);
        Assert.Contains("10/05/2026", html);
    }

    [Fact]
    public void Template_calcula_idade_correta_para_nascido_em_29_02_no_dia_28_de_ano_nao_bissexto()
    {
        var usuario = CriarUsuario("Bruno", new DateOnly(2000, 2, 29));
        var dataReferencia = new DateOnly(2025, 2, 28);

        var texto = MensagemAniversario.Texto(usuario, dataReferencia);
        var html = MensagemAniversario.Html(usuario, dataReferencia);

        Assert.Contains("Bruno", texto);
        Assert.Contains("25 anos", texto);
        Assert.Contains("28/02/2025", texto);

        Assert.Contains("Bruno", html);
        Assert.Contains("25 anos", html);
        Assert.Contains("28/02/2025", html);
    }

    [Fact]
    public void MessageId_usa_o_dominio_do_remetente()
    {
        var messageId = MensagemAniversario.MessageId(42, 2026, "exemplo.com");

        Assert.Equal("<aniversario-42-2026@exemplo.com>", messageId);
    }

    [Theory]
    [InlineData("RabbitMq:Host")]
    [InlineData("RabbitMq:User")]
    [InlineData("RabbitMq:Password")]
    public void Conexao_rabbitmq_falha_quando_configuracao_obrigatoria_esta_ausente(string chaveAusente)
    {
        var dados = new Dictionary<string, string?>
        {
            ["RabbitMq:Host"] = "localhost",
            ["RabbitMq:User"] = "bdayflowuser",
            ["RabbitMq:Password"] = "bdayflowdev"
        };
        dados.Remove(chaveAusente);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(dados)
            .Build();

        var erro = Assert.Throws<InvalidOperationException>(() => RabbitMqConexoes.Criar(config));
        Assert.Contains(chaveAusente, erro.Message);
    }

    private static Usuario CriarUsuario(string nome, DateOnly dataNascimento) =>
        Usuario.Criar(
            nome,
            "Teste",
            "teste@exemplo.com",
            Genero.Outro,
            dataNascimento,
            new[]
            {
                new DadosEndereco("89010000", "Rua Teste", "10", null, "Centro", "Blumenau", "SC", true)
            },
            TimeProvider.System);
}
