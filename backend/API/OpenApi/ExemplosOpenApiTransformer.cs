using System.Text.Json.Nodes;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace BdayFlow.API.OpenApi;

/// <summary>
/// Preenche exemplos de requisição e resposta no documento OpenAPI/Swagger
/// para todos os endpoints e códigos de retorno da API.
/// </summary>
internal sealed class ExemplosOpenApiTransformer : IOpenApiOperationTransformer
{
    public Task TransformAsync(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        var method = context.Description.HttpMethod?.ToUpperInvariant() ?? "";
        var path = context.Description.RelativePath?.TrimEnd('/') ?? "";

        DefinirExemploRequisicao(operation, method, path);
        DefinirExemplosResposta(operation, method, path);

        return Task.CompletedTask;
    }

    private static void DefinirExemploRequisicao(OpenApiOperation operation, string method, string path)
    {
        if (operation.RequestBody?.Content is null ||
            !operation.RequestBody.Content.TryGetValue("application/json", out var mediaType))
        {
            return;
        }

        JsonNode? exemplo = (method, path) switch
        {
            ("POST", "api/v1/usuarios") => ExemploCriarUsuario(),
            ("PUT", "api/v1/usuarios/{id}") => ExemploAtualizarUsuario(),
            ("POST", "api/v1/usuarios/{id}/enderecos") => ExemploEndereco(principal: true),
            ("PUT", "api/v1/usuarios/{id}/enderecos/{enderecoId}") => ExemploEndereco(principal: true),
            ("POST", "api/v1/rotinas/aniversariantes/execucoes") => new JsonObject
            {
                ["data"] = "2026-12-10"
            },
            _ => null
        };

        if (exemplo is not null)
            mediaType.Example = exemplo;
    }

    private static void DefinirExemplosResposta(OpenApiOperation operation, string method, string path)
    {
        if (operation.Responses is null)
            return;

        JsonNode? sucesso = (method, path) switch
        {
            ("GET", "api/v1/usuarios") => ExemploPaginaUsuarios(),
            ("POST", "api/v1/usuarios") => ExemploUsuarioResponse(),
            ("GET", "api/v1/usuarios/{id}") => ExemploUsuarioResponse(),
            ("PUT", "api/v1/usuarios/{id}") => ExemploUsuarioResponse(),
            ("POST", "api/v1/usuarios/{id}/enderecos") => ExemploEnderecoResponse(principal: true),
            ("PUT", "api/v1/usuarios/{id}/enderecos/{enderecoId}") => ExemploEnderecoResponse(principal: true),
            ("POST", "api/v1/rotinas/aniversariantes/execucoes") => new JsonObject
            {
                ["dataReferencia"] = "2026-12-10"
            },
            ("GET", "api/v1/notificacoes") => ExemploPaginaNotificacoes(),
            _ => null
        };

        if (sucesso is not null)
        {
            foreach (var statusSucesso in new[] { "200", "201", "202" })
                AplicarExemplo(operation, statusSucesso, sucesso);
        }

        var instancia = "/" + path;

        AplicarExemplo(operation, "400", new JsonObject
        {
            ["type"] = "https://tools.ietf.org/html/rfc9110#section-15.5.1",
            ["title"] = "Dados de entrada inválidos",
            ["status"] = 400,
            ["detail"] = "Um ou mais campos são inválidos. Corrija os erros indicados e tente novamente.",
            ["instance"] = instancia,
            ["traceId"] = "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-00",
            ["errors"] = new JsonObject
            {
                ["enderecos[0].cep"] = new JsonArray("O CEP deve conter exatamente 8 dígitos, sem máscara.")
            }
        });

        AplicarExemplo(operation, "404", new JsonObject
        {
            ["title"] = "Recurso não encontrado",
            ["status"] = 404,
            ["detail"] = "Usuário não encontrado.",
            ["instance"] = instancia,
            ["traceId"] = "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-00"
        });

        AplicarExemplo(operation, "409", new JsonObject
        {
            ["title"] = "Conflito",
            ["status"] = 409,
            ["detail"] = "Já existe um usuário cadastrado com este e-mail.",
            ["instance"] = instancia,
            ["traceId"] = "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-00",
            ["errors"] = new JsonObject
            {
                ["email"] = new JsonArray("Já existe um usuário cadastrado com este e-mail.")
            }
        });

        AplicarExemplo(operation, "422", new JsonObject
        {
            ["title"] = "Regra de negócio violada",
            ["status"] = 422,
            ["detail"] = "Não é permitido remover o único endereço do usuário.",
            ["instance"] = instancia,
            ["traceId"] = "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-00"
        });

        AplicarExemplo(operation, "500", new JsonObject
        {
            ["title"] = "Erro interno",
            ["status"] = 500,
            ["detail"] = "Ocorreu um erro inesperado. Se o problema persistir, informe o traceId ao suporte.",
            ["instance"] = instancia,
            ["traceId"] = "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-00"
        });
    }

    private static void AplicarExemplo(OpenApiOperation operation, string statusCode, JsonNode exemplo)
    {
        if (operation.Responses is null || !operation.Responses.TryGetValue(statusCode, out var response))
            return;

        if (response.Content is null)
            return;

        foreach (var content in response.Content.Values)
            content.Example = exemplo.DeepClone();
    }

    private static JsonObject ExemploCriarUsuario() => new()
    {
        ["nome"] = "Ana",
        ["sobrenome"] = "Silva",
        ["email"] = "ana.silva@exemplo.com",
        ["genero"] = "Feminino",
        ["dataNascimento"] = "1990-05-20",
        ["enderecos"] = new JsonArray(ExemploEndereco(principal: true))
    };

    private static JsonObject ExemploAtualizarUsuario() => new()
    {
        ["nome"] = "Ana",
        ["sobrenome"] = "Silva",
        ["email"] = "ana.silva@exemplo.com",
        ["genero"] = "PrefiroNaoInformar",
        ["dataNascimento"] = "1990-05-20"
    };

    private static JsonObject ExemploEndereco(bool principal) => new()
    {
        ["cep"] = "89010000",
        ["logradouro"] = "Rua XV de Novembro",
        ["numero"] = "100",
        ["complemento"] = "Sala 2",
        ["bairro"] = "Centro",
        ["cidade"] = "Blumenau",
        ["uf"] = "SC",
        ["principal"] = principal
    };

    private static JsonObject ExemploEnderecoResponse(bool principal) => new()
    {
        ["id"] = 10,
        ["usuarioId"] = 1,
        ["cep"] = "89010000",
        ["logradouro"] = "Rua XV de Novembro",
        ["numero"] = "100",
        ["complemento"] = "Sala 2",
        ["bairro"] = "Centro",
        ["cidade"] = "Blumenau",
        ["uf"] = "SC",
        ["principal"] = principal
    };

    private static JsonObject ExemploUsuarioResponse() => new()
    {
        ["id"] = 1,
        ["nome"] = "Ana",
        ["sobrenome"] = "Silva",
        ["email"] = "ana.silva@exemplo.com",
        ["genero"] = "Feminino",
        ["dataNascimento"] = "1990-05-20",
        ["dataCadastro"] = "2026-12-10T11:00:00Z",
        ["dataAtualizacao"] = "2026-12-10T11:00:00Z",
        ["enderecos"] = new JsonArray(ExemploEnderecoResponse(principal: true))
    };

    private static JsonObject ExemploPaginaUsuarios() => new()
    {
        ["items"] = new JsonArray(new JsonObject
        {
            ["id"] = 1,
            ["nome"] = "Ana",
            ["sobrenome"] = "Silva",
            ["email"] = "ana.silva@exemplo.com",
            ["genero"] = "Feminino",
            ["dataNascimento"] = "1990-05-20"
        }),
        ["pagina"] = 1,
        ["tamanhoPagina"] = 10,
        ["total"] = 1
    };

    private static JsonObject ExemploPaginaNotificacoes() => new()
    {
        ["items"] = new JsonArray(new JsonObject
        {
            ["id"] = 1,
            ["usuarioId"] = 1,
            ["usuarioNome"] = "Ana Aniversariante",
            ["email"] = "aniversariante.hoje@exemplo.com",
            ["ano"] = 2026,
            ["dataReferencia"] = "2026-12-10",
            ["status"] = "Enviado",
            ["tentativas"] = 1,
            ["dataEnvio"] = "2026-12-10T11:00:05Z",
            ["erro"] = null
        }),
        ["pagina"] = 1,
        ["tamanhoPagina"] = 10,
        ["total"] = 1
    };
}
