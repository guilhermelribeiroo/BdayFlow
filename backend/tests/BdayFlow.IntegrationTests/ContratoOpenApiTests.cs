using System.Text;
using System.Text.Json;
using BdayFlow.Domain.Entities;
using BdayFlow.Domain.Enums;
using BdayFlow.IntegrationTests.Support;
using Xunit;

namespace BdayFlow.IntegrationTests;

/// <summary>
/// Trava o contrato que o frontend consome: o documento OpenAPI vivo precisa conferir
/// com o snapshot versionado (frontend/openapi/v1.json), os tipos gerados do frontend
/// precisam conter rotas/enums/schemas atuais, e os limites de validação replicados
/// em validators.ts precisam bater com as constantes do Domain. Mudou o contrato?
/// Atualize snapshot + tipos (npm run generate:api) e os limites no mesmo commit.
/// </summary>
[Collection(ColecaoApi.Nome)]
public class ContratoOpenApiTests
{
    private readonly HttpClient _cliente;

    public ContratoOpenApiTests(AmbienteDeTeste ambiente) => _cliente = ambiente.Cliente;

    [Fact]
    public async Task Documento_openapi_confere_com_snapshot_versionado()
    {
        var vivo = await ObterDocumentoCanonicoAsync();
        var snapshot = Canonico(JsonDocument.Parse(
            await File.ReadAllTextAsync(CaminhoDoRepo("frontend/openapi/v1.json"))).RootElement);

        Assert.True(vivo == snapshot,
            "OpenAPI vivo diverge de frontend/openapi/v1.json. Se a mudança foi intencional, "
            + "atualize o snapshot (API no ar) e rode `npm run generate:api` no frontend.");
    }

    [Fact]
    public async Task Rotas_e_enums_do_contrato()
    {
        var doc = await ObterDocumentoAsync();
        var paths = doc.GetProperty("paths").EnumerateObject().Select(p => p.Name).ToHashSet();

        string[] rotasEsperadas =
        [
            "/api/v1/notificacoes",
            "/api/v1/rotinas/aniversariantes/execucoes",
            "/api/v1/usuarios",
            "/api/v1/usuarios/{id}",
            "/api/v1/usuarios/{id}/enderecos",
            "/api/v1/usuarios/{id}/enderecos/{enderecoId}",
            "/api/v1/ceps/{cep}",
        ];
        Assert.Equal(rotasEsperadas.ToHashSet(), paths);

        var schemas = doc.GetProperty("components").GetProperty("schemas");
        Assert.Equal(Enum.GetNames<Genero>(),
            schemas.GetProperty("Genero").GetProperty("enum").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal(Enum.GetNames<StatusNotificacao>(),
            schemas.GetProperty("StatusNotificacao").GetProperty("enum").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public async Task Schemas_principais_tem_as_propriedades_do_contrato()
    {
        var schemas = (await ObterDocumentoAsync())
            .GetProperty("components").GetProperty("schemas");

        AssertPropriedades(schemas, "CriarUsuarioRequest",
            ["nome", "sobrenome", "email", "genero", "dataNascimento", "enderecos"]);
        AssertPropriedades(schemas, "AtualizarUsuarioRequest",
            ["nome", "sobrenome", "email", "genero", "dataNascimento"]);
        AssertPropriedades(schemas, "CriarEnderecoRequest",
            ["cep", "logradouro", "numero", "complemento", "bairro", "cidade", "uf", "principal"]);
        AssertPropriedades(schemas, "UsuarioResponse",
            ["id", "nome", "sobrenome", "email", "genero", "dataNascimento", "dataCadastro", "dataAtualizacao", "enderecos"]);
        AssertPropriedades(schemas, "UsuarioResumo",
            ["id", "nome", "sobrenome", "email", "genero", "dataNascimento"]);
        AssertPropriedades(schemas, "EnderecoResponse",
            ["id", "usuarioId", "cep", "logradouro", "numero", "complemento", "bairro", "cidade", "uf", "principal"]);
        AssertPropriedades(schemas, "NotificacaoResponse",
            ["id", "usuarioId", "usuarioNome", "email", "ano", "dataReferencia", "status", "tentativas", "dataEnvio", "erro"]);
        AssertPropriedades(schemas, "EnderecoPorCepResponse",
            ["cep", "logradouro", "bairro", "cidade", "uf"]);
        AssertPropriedades(schemas, "PagedResultOfUsuarioResumo",
            ["items", "pagina", "tamanhoPagina", "total"]);
        AssertPropriedades(schemas, "PagedResultOfNotificacaoResponse",
            ["items", "pagina", "tamanhoPagina", "total"]);
    }

    [Fact]
    public async Task Tipos_gerados_do_frontend_contem_rotas_enums_e_schemas()
    {
        var doc = await ObterDocumentoAsync();
        var gerado = await File.ReadAllTextAsync(
            CaminhoDoRepo("frontend/src/app/core/models/api.generated.ts"));

        foreach (var path in doc.GetProperty("paths").EnumerateObject())
            Assert.Contains($"\"{path.Name}\"", gerado);

        var schemas = doc.GetProperty("components").GetProperty("schemas");
        foreach (var schema in schemas.EnumerateObject())
            Assert.Contains($"\"{schema.Name}\"", gerado);

        foreach (var enumName in new[] { "Genero", "StatusNotificacao" })
        {
            foreach (var value in schemas.GetProperty(enumName).GetProperty("enum").EnumerateArray())
                Assert.Contains($"\"{value.GetString()}\"", gerado);
        }
    }

    [Fact]
    public async Task Limites_de_validacao_do_frontend_conferem_com_o_dominio()
    {
        var validators = await File.ReadAllTextAsync(
            CaminhoDoRepo("frontend/src/app/core/utils/validators.ts"));

        Assert.Contains($"maxLength({Usuario.TamanhoMaximoEmail})", validators);
        Assert.Contains($"idadeMinima({Usuario.IdadeMinima})", validators);
        Assert.Contains($"maxLength({Endereco.TamanhoMaximoLogradouro})", validators);
        Assert.Contains($"maxLength({Endereco.TamanhoMaximoNumero})", validators);
        Assert.Contains($"/^\\d{{{Endereco.TamanhoCep}}}$/", validators);

        // Nome, sobrenome, complemento, bairro e cidade compartilham o mesmo teto (100).
        var ocorrencias = validators.Split($"maxLength({Usuario.TamanhoMaximoNome})").Length - 1;
        Assert.True(ocorrencias >= 5,
            $"Esperadas ao menos 5 ocorrências de maxLength({Usuario.TamanhoMaximoNome}) em validators.ts; encontradas {ocorrencias}.");
    }

    private async Task<JsonElement> ObterDocumentoAsync()
    {
        var json = await _cliente.GetStringAsync("/openapi/v1.json");
        return JsonDocument.Parse(json).RootElement.Clone();
    }

    private async Task<string> ObterDocumentoCanonicoAsync() =>
        Canonico(await ObterDocumentoAsync());

    private static void AssertPropriedades(JsonElement schemas, string nome, string[] esperadas)
    {
        var atuais = schemas.GetProperty(nome).GetProperty("properties")
            .EnumerateObject().Select(p => p.Name).ToHashSet();
        Assert.Equal(esperadas.ToHashSet(), atuais);
    }

    private static string Canonico(JsonElement elemento)
    {
        var sb = new StringBuilder();
        EscreverCanonico(elemento, sb, ehRaiz: true);
        return sb.ToString();
    }

    private static void EscreverCanonico(JsonElement elemento, StringBuilder sb, bool ehRaiz = false)
    {
        switch (elemento.ValueKind)
        {
            case JsonValueKind.Object:
                sb.Append('{');
                var primeiro = true;
                // "servers" deriva do Host da requisição (localhost:8080 no Docker,
                // localhost no test host) — não faz parte do contrato, fica fora.
                var props = elemento.EnumerateObject()
                    .Where(p => !(ehRaiz && p.Name == "servers"))
                    .OrderBy(p => p.Name, StringComparer.Ordinal);
                foreach (var prop in props)
                {
                    if (!primeiro) sb.Append(',');
                    primeiro = false;
                    sb.Append(JsonSerializer.Serialize(prop.Name)).Append(':');
                    EscreverCanonico(prop.Value, sb);
                }
                sb.Append('}');
                break;
            case JsonValueKind.Array:
                sb.Append('[');
                var primeiroItem = true;
                foreach (var item in elemento.EnumerateArray())
                {
                    if (!primeiroItem) sb.Append(',');
                    primeiroItem = false;
                    EscreverCanonico(item, sb);
                }
                sb.Append(']');
                break;
            case JsonValueKind.String:
                // Quebra de linha dos comentários XML varia por SO do build (CRLF x LF) — normaliza.
                var texto = elemento.GetString()!.Replace("\r\n", "\n").Replace("\r", "\n");
                sb.Append(JsonSerializer.Serialize(texto));
                break;
            case JsonValueKind.Number:
                sb.Append(elemento.GetRawText());
                break;
            default:
                sb.Append(elemento.GetRawText());
                break;
        }
    }

    private static string CaminhoDoRepo(string relativo)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidato = Path.Combine(dir.FullName, relativo.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(candidato))
                return candidato;
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException(
            $"Não foi possível localizar {relativo} subindo a partir de {AppContext.BaseDirectory}.");
    }
}
