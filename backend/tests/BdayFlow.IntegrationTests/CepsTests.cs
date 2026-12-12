using System.Net;
using System.Text.Json;
using BdayFlow.IntegrationTests.Support;
using Xunit;

namespace BdayFlow.IntegrationTests;

[Collection(ColecaoApi.Nome)]
public sealed class CepsTests(AmbienteDeTeste ambiente)
{
    [Theory]
    [InlineData("123")]
    [InlineData("890100000")]
    [InlineData("abcdefgh")]
    public async Task Cep_invalido_retorna_400_problem_details(string cep)
    {
        var resposta = await ambiente.Cliente.GetAsync($"/api/v1/ceps/{cep}");

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        using var documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = documento.RootElement;
        Assert.Equal("Dados de entrada inválidos", raiz.GetProperty("title").GetString());
        Assert.True(raiz.GetProperty("errors").TryGetProperty("cep", out _));
    }
}
