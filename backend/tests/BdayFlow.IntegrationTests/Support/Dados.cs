using System.Net.Http.Json;
using System.Text.Json;

namespace BdayFlow.IntegrationTests.Support;

internal static class Dados
{
    public static string EmailUnico() => $"{Guid.NewGuid():N}@exemplo.com";

    public static object Endereco(bool principal = true, string cep = "89010000", string numero = "100") => new
    {
        cep,
        logradouro = "Rua XV de Novembro",
        numero,
        complemento = "Sala 2",
        bairro = "Centro",
        cidade = "Blumenau",
        uf = "SC",
        principal
    };

    public static object Usuario(
        string? email = null,
        string genero = "Feminino",
        string? dataNascimento = null,
        params object[] enderecos) => new
    {
        nome = "Ana",
        sobrenome = "Silva",
        email = email ?? EmailUnico(),
        genero,
        dataNascimento = dataNascimento ?? "1990-05-20",
        enderecos = enderecos.Length == 0 ? new[] { Endereco() } : enderecos
    };

    public static async Task<JsonElement> LerJsonAsync(this HttpResponseMessage resposta)
    {
        using var documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return documento.RootElement.Clone();
    }

    public static IEnumerable<string> CamposComErro(this JsonElement problema) =>
        problema.GetProperty("errors").EnumerateObject().Select(p => p.Name);
}
