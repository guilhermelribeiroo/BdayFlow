using System.Text.Json;
using System.Text.Json.Serialization;

namespace BdayFlow.API;

/// <summary>
/// Opções JSON da API em um só lugar (MVC, HttpJson e exemplos do OpenAPI):
/// web defaults (camelCase) e enums como texto (ex.: "Feminino"); números são rejeitados.
/// </summary>
internal static class OpcoesJson
{
    /// <summary>Política de nomes usada na serialização (web defaults = camelCase).</summary>
    public static JsonNamingPolicy NomeDePropriedade { get; } = JsonNamingPolicy.CamelCase;

    public static JsonSerializerOptions Criar()
    {
        var opcoes = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        Configurar(opcoes);
        return opcoes;
    }

    public static void Configurar(JsonSerializerOptions opcoes) =>
        opcoes.Converters.Add(
            new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false));
}
