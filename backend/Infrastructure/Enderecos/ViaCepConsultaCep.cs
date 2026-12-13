using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BdayFlow.Application.Enderecos;

namespace BdayFlow.Infrastructure.Enderecos;

/// <summary>
/// Consulta o ViaCEP. CEP inexistente retorna `null`; falhas transitórias
/// (rede, timeout, 5xx ou resposta inválida) viram
/// <see cref="ConsultaCepIndisponivelException"/> para não serem cacheadas.
/// </summary>
public sealed class ViaCepConsultaCep(HttpClient httpClient) : IConsultaCepExterna
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<EnderecoPorCepResponse?> BuscarAsync(
        string digitos,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var resposta = await httpClient.GetAsync($"{digitos}/json/", cancellationToken);

            // O ViaCEP usa 400 para CEP malformado/inexistente; aqui os dígitos já foram validados.
            if (resposta.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.NotFound)
                return null;

            if (!resposta.IsSuccessStatusCode)
            {
                throw new ConsultaCepIndisponivelException(
                    $"O provedor de CEP retornou HTTP {(int)resposta.StatusCode}.");
            }

            var dados = await resposta.Content.ReadFromJsonAsync<ViaCepResponse>(JsonOptions, cancellationToken);
            if (dados is null || dados.Erro == true)
                return null;

            return new EnderecoPorCepResponse(
                digitos,
                dados.Logradouro?.Trim() ?? string.Empty,
                dados.Bairro?.Trim() ?? string.Empty,
                dados.Localidade?.Trim() ?? string.Empty,
                dados.Uf?.Trim().ToUpperInvariant() ?? string.Empty);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException)
        {
            throw new ConsultaCepIndisponivelException(
                "Não foi possível consultar o provedor de CEP.", ex);
        }
    }

    private sealed record ViaCepResponse(
        [property: JsonPropertyName("cep")] string? Cep,
        [property: JsonPropertyName("logradouro")] string? Logradouro,
        [property: JsonPropertyName("bairro")] string? Bairro,
        [property: JsonPropertyName("localidade")] string? Localidade,
        [property: JsonPropertyName("uf")] string? Uf,
        [property: JsonPropertyName("erro")]
        [property: JsonConverter(typeof(BooleanoOuTextoConverter))]
        bool? Erro);

    /// <summary>
    /// O ViaCEP retorna `"erro": true` em algumas versões e `"erro": "true"`
    /// na resposta atual para CEP inexistente. Aceita os dois formatos para
    /// que o caso seja tratado como não encontrado, e não como indisponibilidade.
    /// </summary>
    private sealed class BooleanoOuTextoConverter : JsonConverter<bool?>
    {
        public override bool? Read(
            ref Utf8JsonReader reader,
            Type typeToConvert,
            JsonSerializerOptions options) =>
            reader.TokenType switch
            {
                JsonTokenType.True => true,
                JsonTokenType.False => false,
                JsonTokenType.Null => null,
                JsonTokenType.String when bool.TryParse(reader.GetString(), out var valor) => valor,
                _ => throw new JsonException("O campo 'erro' deve ser booleano ou texto booleano.")
            };

        public override void Write(
            Utf8JsonWriter writer,
            bool? value,
            JsonSerializerOptions options)
        {
            if (value is null)
                writer.WriteNullValue();
            else
                writer.WriteBooleanValue(value.Value);
        }
    }
}
