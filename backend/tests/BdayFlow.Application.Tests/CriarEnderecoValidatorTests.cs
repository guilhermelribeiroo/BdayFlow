using BdayFlow.Application.Enderecos;
using BdayFlow.Application.Tests.Support;
using Xunit;

namespace BdayFlow.Application.Tests;

public class CriarEnderecoValidatorTests
{
    private static readonly CriarEnderecoValidator Validador = new();

    private static async Task<Dictionary<string, string[]>> ErrosAsync(CriarEnderecoRequest request)
    {
        var resultado = await Validador.ValidateAsync(request);

        return resultado.Errors
            .GroupBy(e => e.PropertyName)
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
    }

    [Fact]
    public async Task Endereco_valido_nao_tem_erros()
    {
        Assert.Equal(0, (await ErrosAsync(Requests.Endereco())).Count);
    }

    [Theory]
    [InlineData("1234567")]
    [InlineData("123456789")]
    [InlineData("89010-000")]
    [InlineData("8901000a")]
    [InlineData(" 89010000")]
    public async Task Cep_fora_do_formato_e_rejeitado(string cep)
    {
        var erros = await ErrosAsync(Requests.Endereco(cep: cep));

        Assert.Equal("O CEP deve conter exatamente 8 dígitos, sem máscara.", erros["Cep"][0]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Cep_vazio_gera_uma_unica_mensagem_de_obrigatoriedade(string? cep)
    {
        var erros = await ErrosAsync(Requests.Endereco() with { Cep = cep });

        Assert.Single(erros["Cep"]);
        Assert.Equal("O CEP é obrigatório.", erros["Cep"][0]);
    }

    [Theory]
    [InlineData("12A", "O número deve conter somente dígitos.")]
    [InlineData("S/N", "O número deve conter somente dígitos.")]
    [InlineData("12345678901", "O número deve ter no máximo 10 dígitos.")]
    [InlineData("", "O número é obrigatório.")]
    public async Task Numero_invalido_e_rejeitado(string numero, string mensagem)
    {
        var erros = await ErrosAsync(Requests.Endereco(numero: numero));

        Assert.Equal(mensagem, erros["Numero"][0]);
    }

    [Theory]
    [InlineData("XX")]
    [InlineData("S")]
    [InlineData("SCC")]
    [InlineData("")]
    public async Task Uf_invalida_e_rejeitada(string uf)
    {
        var erros = await ErrosAsync(Requests.Endereco(uf: uf));

        Assert.True(erros.ContainsKey("Uf"));
    }

    [Theory]
    [InlineData("SC")]
    [InlineData("sp")]
    [InlineData("DF")]
    public async Task Uf_valida_e_aceita_em_qualquer_caixa(string uf)
    {
        Assert.Equal(0, (await ErrosAsync(Requests.Endereco(uf: uf))).Count);
    }

    [Fact]
    public async Task Limites_de_tamanho_do_pdf_sao_respeitados()
    {
        var noLimite = Requests.Endereco() with
        {
            Logradouro = new string('a', 150),
            Complemento = new string('b', 100),
            Bairro = new string('c', 100),
            Cidade = new string('d', 100)
        };
        Assert.Equal(0, (await ErrosAsync(noLimite)).Count);

        var acimaDoLimite = Requests.Endereco() with
        {
            Logradouro = new string('a', 151),
            Complemento = new string('b', 101),
            Bairro = new string('c', 101),
            Cidade = new string('d', 101)
        };
        var erros = await ErrosAsync(acimaDoLimite);

        Assert.Equal("O logradouro deve ter no máximo 150 caracteres.", erros["Logradouro"][0]);
        Assert.Equal("O complemento deve ter no máximo 100 caracteres.", erros["Complemento"][0]);
        Assert.Equal("O bairro deve ter no máximo 100 caracteres.", erros["Bairro"][0]);
        Assert.Equal("A cidade deve ter no máximo 100 caracteres.", erros["Cidade"][0]);
    }

    [Fact]
    public async Task Complemento_e_opcional_mas_os_demais_campos_sao_obrigatorios()
    {
        var semComplemento = Requests.Endereco() with { Complemento = null };
        Assert.Equal(0, (await ErrosAsync(semComplemento)).Count);

        var vazio = new CriarEnderecoRequest(null, null, null, null, null, null, null, false);
        var erros = await ErrosAsync(vazio);

        Assert.Equal(
            new[] { "Cep", "Logradouro", "Numero", "Bairro", "Cidade", "Uf" }.OrderBy(x => x),
            erros.Keys.OrderBy(x => x));
    }
}
