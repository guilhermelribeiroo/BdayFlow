using BdayFlow.Domain.Entities;
using BdayFlow.Domain.Exceptions;
using BdayFlow.Domain.Tests.Support;
using Xunit;

namespace BdayFlow.Domain.Tests;

public class EnderecoValidacaoTests
{
    [Fact]
    public void Endereco_valido_e_gravado_com_cep_sem_mascara_e_uf_em_maiusculas()
    {
        var usuario = Fabrica.Usuario(enderecos: new[] { Fabrica.Endereco(uf: "sc") });

        var endereco = usuario.Enderecos.Single();

        Assert.Equal("89010000", endereco.Cep);
        Assert.Equal("SC", endereco.Uf);
        Assert.Equal("Centro", endereco.Bairro);
    }

    [Theory]
    [InlineData("1234567")]     // 7 dígitos
    [InlineData("123456789")]   // 9 dígitos
    [InlineData("89010-000")]   // com máscara
    [InlineData("8901000a")]    // letra
    [InlineData("")]
    public void Cep_fora_do_formato_de_8_digitos_e_rejeitado(string cep)
    {
        var excecao = Assert.Throws<DomainException>(
            () => Fabrica.Usuario(enderecos: new[] { Fabrica.Endereco(cep: cep) }));

        Assert.Contains("CEP", excecao.Message);
    }

    [Theory]
    [InlineData("12A")]
    [InlineData("1 2")]
    [InlineData("S/N")]
    [InlineData("")]
    public void Numero_deve_conter_somente_digitos(string numero)
    {
        Assert.Throws<DomainException>(
            () => Fabrica.Usuario(enderecos: new[] { Fabrica.Endereco(numero: numero) }));
    }

    [Theory]
    [InlineData("XX")]
    [InlineData("S")]
    [InlineData("SCC")]
    [InlineData("")]
    public void Uf_deve_ser_uma_sigla_valida(string uf)
    {
        Assert.Throws<DomainException>(
            () => Fabrica.Usuario(enderecos: new[] { Fabrica.Endereco(uf: uf) }));
    }

    [Fact]
    public void Todas_as_27_unidades_federativas_sao_validas()
    {
        Assert.Equal(27, Domain.Common.UnidadesFederativas.Todas.Count);
        Assert.True(Domain.Common.UnidadesFederativas.EhValida("SC"));
        Assert.True(Domain.Common.UnidadesFederativas.EhValida("df"));
        Assert.False(Domain.Common.UnidadesFederativas.EhValida("XX"));
        Assert.False(Domain.Common.UnidadesFederativas.EhValida(null));
    }

    [Fact]
    public void Limites_de_tamanho_do_endereco_sao_respeitados()
    {
        DadosEndereco Com(string logradouro, string? complemento, string bairro, string cidade) =>
            new("89010000", logradouro, "10", complemento, bairro, cidade, "SC", true);

        // limites exatos passam
        Fabrica.Usuario(enderecos: new[]
        {
            Com(new string('a', 150), new string('b', 100), new string('c', 100), new string('d', 100))
        });

        // um caractere a mais falha, campo a campo
        Assert.Throws<DomainException>(() => Fabrica.Usuario(
            enderecos: new[] { Com(new string('a', 151), null, "Centro", "Blumenau") }));
        Assert.Throws<DomainException>(() => Fabrica.Usuario(
            enderecos: new[] { Com("Rua A", new string('b', 101), "Centro", "Blumenau") }));
        Assert.Throws<DomainException>(() => Fabrica.Usuario(
            enderecos: new[] { Com("Rua A", null, new string('c', 101), "Blumenau") }));
        Assert.Throws<DomainException>(() => Fabrica.Usuario(
            enderecos: new[] { Com("Rua A", null, "Centro", new string('d', 101)) }));
    }

    [Fact]
    public void Logradouro_bairro_e_cidade_sao_obrigatorios_e_complemento_e_opcional()
    {
        DadosEndereco Com(string logradouro, string? complemento, string bairro, string cidade) =>
            new("89010000", logradouro, "10", complemento, bairro, cidade, "SC", true);

        Assert.Throws<DomainException>(() => Fabrica.Usuario(
            enderecos: new[] { Com(" ", null, "Centro", "Blumenau") }));
        Assert.Throws<DomainException>(() => Fabrica.Usuario(
            enderecos: new[] { Com("Rua A", null, "", "Blumenau") }));
        Assert.Throws<DomainException>(() => Fabrica.Usuario(
            enderecos: new[] { Com("Rua A", null, "Centro", " ") }));

        var usuario = Fabrica.Usuario(
            enderecos: new[] { Com("Rua A", "   ", "Centro", "Blumenau") });

        Assert.Null(usuario.Enderecos.Single().Complemento);
    }
}
