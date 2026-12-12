using System.Text.Json;
using System.Text.Json.Nodes;
using BdayFlow.API.Controllers;
using BdayFlow.API.ErrorHandling;
using BdayFlow.Application.Common;
using BdayFlow.Application.Enderecos;
using BdayFlow.Application.Notificacoes;
using BdayFlow.Application.Rotinas;
using BdayFlow.Application.Usuarios;
using BdayFlow.Domain.Entities;
using BdayFlow.Domain.Enums;
using BdayFlow.Domain.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace BdayFlow.API.OpenApi;

/// <summary>
/// Preenche exemplos de requisição e resposta no documento OpenAPI/Swagger
/// para todos os endpoints e códigos de retorno da API.
/// Os exemplos são instâncias dos DTOs reais, serializadas com as mesmas
/// opções JSON da API — renomear um campo de DTO quebra a compilação aqui
/// em vez de deixar o exemplo desatualizado em silêncio. Os erros são gerados
/// por <see cref="ProblemasHttp"/>, a mesma factory das respostas reais, e as
/// mensagens de regra de negócio vêm das constantes do domínio.
/// </summary>
internal sealed class ExemplosOpenApiTransformer : IOpenApiOperationTransformer
{
    private static readonly JsonSerializerOptions JsonOptions = OpcoesJson.Criar();
    private static readonly DateOnly DataExemplo = new(2026, 12, 10);

    public Task TransformAsync(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        // Identifica a operação por controller/ação (estável) em vez de combinar
        // método + template de rota, que quebraria o exemplo em silêncio ao renomear.
        if (context.Description.ActionDescriptor is not ControllerActionDescriptor acao)
            return Task.CompletedTask;

        var caminho = context.Description.RelativePath?.TrimEnd('/') ?? "";

        DefinirExemploRequisicao(operation, acao.ControllerName, acao.ActionName);
        DefinirExemplosResposta(operation, acao.ControllerName, acao.ActionName, caminho);

        return Task.CompletedTask;
    }

    private static void DefinirExemploRequisicao(
        OpenApiOperation operation,
        string controlador,
        string acao)
    {
        if (operation.RequestBody?.Content is null ||
            !operation.RequestBody.Content.TryGetValue("application/json", out var mediaType))
        {
            return;
        }

        object? exemplo = (controlador, acao) switch
        {
            ("Usuarios", "Criar") => ExemploCriarUsuario(),
            ("Usuarios", "Atualizar") => ExemploAtualizarUsuario(),
            ("Usuarios", "AdicionarEndereco") => ExemploEndereco(principal: true),
            ("Usuarios", "AtualizarEndereco") => ExemploEndereco(principal: true),
            ("Rotinas", "Executar") => new ExecutarRotinaRequest(DataExemplo),
            _ => null
        };

        if (exemplo is not null)
            mediaType.Example = Serializar(exemplo);
    }

    private static void DefinirExemplosResposta(
        OpenApiOperation operation,
        string controlador,
        string acao,
        string caminho)
    {
        if (operation.Responses is null)
            return;

        object? sucesso = (controlador, acao) switch
        {
            ("Usuarios", "Listar") => ExemploPaginaUsuarios(),
            ("Usuarios", "Criar") => ExemploUsuarioResponse(),
            ("Usuarios", "ObterPorId") => ExemploUsuarioResponse(),
            ("Usuarios", "Atualizar") => ExemploUsuarioResponse(),
            ("Usuarios", "AdicionarEndereco") => ExemploEnderecoResponse(principal: true),
            ("Usuarios", "AtualizarEndereco") => ExemploEnderecoResponse(principal: true),
            ("Rotinas", "Executar") => new ExecutarRotinaResponse(DataExemplo),
            ("Notificacoes", "Listar") => ExemploPaginaNotificacoes(),
            ("Ceps", "Buscar") => ExemploEnderecoPorCep(),
            _ => null
        };

        if (sucesso is not null)
        {
            var exemploSucesso = Serializar(sucesso);
            foreach (var statusSucesso in new[] { "200", "201", "202" })
                AplicarExemplo(operation, statusSucesso, exemploSucesso);
        }

        var instancia = "/" + caminho;

        var (campo, mensagem) = ErroDeValidacaoExemplo(controlador, acao);
        AplicarExemplo(operation, "400", ExemploValidacao(
            instancia,
            StatusCodes.Status400BadRequest,
            titulo: null,
            detalhe: null,
            erros: new Dictionary<string, string[]> { [campo] = [mensagem] }));

        AplicarExemplo(operation, "404", ExemploProblema(
            instancia,
            StatusCodes.Status404NotFound,
            "Recurso não encontrado",
            MensagemNaoEncontrado(controlador, acao)));

        var mensagemConflito = ConflitoException.EmailJaCadastrado().Message;
        AplicarExemplo(operation, "409", ExemploValidacao(
            instancia,
            StatusCodes.Status409Conflict,
            "Conflito",
            mensagemConflito,
            erros: new Dictionary<string, string[]>
            {
                ["email"] = [mensagemConflito]
            }));

        AplicarExemplo(operation, "422", ExemploProblema(
            instancia,
            StatusCodes.Status422UnprocessableEntity,
            "Regra de negócio violada",
            MensagemRegraDeNegocio(controlador, acao)));

        AplicarExemplo(operation, "500", ExemploProblema(
            instancia,
            StatusCodes.Status500InternalServerError,
            "Erro interno",
            "Ocorreu um erro inesperado. Se o problema persistir, informe o traceId ao suporte."));

        AplicarExemplo(operation, "502", ExemploProblema(
            instancia,
            StatusCodes.Status502BadGateway,
            "Falha no gateway",
            ConsultaCepIndisponivelException.Mensagem));
    }

    /// <summary>Primeiro campo/mensagem que cada operação realmente pode devolver em 400.</summary>
    private static (string Campo, string Mensagem) ErroDeValidacaoExemplo(
        string controlador,
        string acao) =>
        (controlador, acao) switch
        {
            ("Usuarios", "Listar") => ("pagina", MensagensDeValidacao.PaginaForaDoIntervalo),
            ("Notificacoes", "Listar") => ("pagina", MensagensDeValidacao.PaginaForaDoIntervalo),
            ("Usuarios", "Criar") => ("enderecos[0].cep", Endereco.MensagemCepInvalido),
            ("Usuarios", "Atualizar") => ("email", Usuario.MensagemEmailInvalido),
            ("Usuarios", "AdicionarEndereco") => ("cep", Endereco.MensagemCepInvalido),
            ("Usuarios", "AtualizarEndereco") => ("cep", Endereco.MensagemCepInvalido),
            ("Rotinas", "Executar") => ("data", ErrosDeModelo.ValorInvalido),
            ("Ceps", "Buscar") => ("cep", MensagensDeValidacao.CepInvalido),
            _ => ("corpo", ErrosDeModelo.CorpoObrigatorio)
        };

    private static string MensagemNaoEncontrado(string controlador, string acao) =>
        (controlador, acao) switch
        {
            ("Ceps", "Buscar") => NaoEncontradoException.MensagemCepNaoEncontrado,
            ("Usuarios", "AdicionarEndereco" or "AtualizarEndereco" or "RemoverEndereco")
                => NaoEncontradoException.MensagemEnderecoNaoEncontrado,
            _ => NaoEncontradoException.MensagemUsuarioNaoEncontrado
        };

    private static string MensagemRegraDeNegocio(string controlador, string acao) =>
        (controlador, acao) switch
        {
            ("Usuarios", "Criar") => Usuario.MensagemAoMenosUmEndereco,
            ("Usuarios", "Atualizar") => Usuario.MensagemIdadeMinima,
            ("Usuarios", "AdicionarEndereco") => Endereco.MensagemCepInvalido,
            ("Usuarios", "AtualizarEndereco") => Usuario.MensagemDeixarDeSerPrincipal,
            _ => Usuario.MensagemRemoverUnicoEndereco
        };

    private static void AplicarExemplo(OpenApiOperation operation, string statusCode, JsonNode exemplo)
    {
        if (operation.Responses is null || !operation.Responses.TryGetValue(statusCode, out var response))
            return;

        if (response.Content is null)
            return;

        foreach (var content in response.Content.Values)
            content.Example = exemplo.DeepClone();
    }

    private static JsonNode Serializar(object exemplo) =>
        JsonSerializer.SerializeToNode(exemplo, exemplo.GetType(), JsonOptions)!;

    private static DefaultHttpContext CriarHttpContext(string instancia)
    {
        var contexto = new DefaultHttpContext();
        contexto.Request.Path = instancia;
        contexto.TraceIdentifier = "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-00";
        return contexto;
    }

    private static JsonNode ExemploProblema(string instancia, int status, string titulo, string detalhe) =>
        ComInstanciaLegivel(
            Serializar(ProblemasHttp.Criar(CriarHttpContext(instancia), status, titulo, detalhe)),
            instancia);

    private static JsonNode ExemploValidacao(
        string instancia,
        int status,
        string? titulo,
        string? detalhe,
        IDictionary<string, string[]> erros) =>
        ComInstanciaLegivel(
            Serializar(ProblemasHttp.CriarValidacao(
                CriarHttpContext(instancia), erros, status, titulo, detalhe)),
            instancia);

    // O PathString escapa as chaves do template ("{id}" -> "%7Bid%7D"); no exemplo,
    // o placeholder legível é mais útil que a forma escapada.
    private static JsonNode ComInstanciaLegivel(JsonNode problema, string instancia)
    {
        problema["instance"] = instancia;
        return problema;
    }

    private static CriarUsuarioRequest ExemploCriarUsuario() =>
        new(
            "Ana",
            "Silva",
            "ana.silva@exemplo.com",
            Genero.Feminino,
            new DateOnly(1990, 5, 20),
            [ExemploEndereco(principal: true)]);

    private static AtualizarUsuarioRequest ExemploAtualizarUsuario() =>
        new(
            "Ana",
            "Silva",
            "ana.silva@exemplo.com",
            Genero.PrefiroNaoInformar,
            new DateOnly(1990, 5, 20));

    private static CriarEnderecoRequest ExemploEndereco(bool principal) =>
        new(
            "89010000",
            "Rua XV de Novembro",
            "100",
            "Sala 2",
            "Centro",
            "Blumenau",
            "SC",
            principal);

    private static EnderecoPorCepResponse ExemploEnderecoPorCep() =>
        new(
            "89010000",
            "Rua XV de Novembro",
            "Centro",
            "Blumenau",
            "SC");

    private static EnderecoResponse ExemploEnderecoResponse(bool principal) =>
        new(
            10,
            1,
            "89010000",
            "Rua XV de Novembro",
            "100",
            "Sala 2",
            "Centro",
            "Blumenau",
            "SC",
            principal);

    private static UsuarioResponse ExemploUsuarioResponse() =>
        new(
            1,
            "Ana",
            "Silva",
            "ana.silva@exemplo.com",
            Genero.Feminino,
            new DateOnly(1990, 5, 20),
            new DateTime(2026, 12, 10, 11, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 10, 11, 0, 0, DateTimeKind.Utc),
            [ExemploEnderecoResponse(principal: true)]);

    private static PagedResult<UsuarioResumo> ExemploPaginaUsuarios() =>
        new(
            [
                new UsuarioResumo(
                    1,
                    "Ana",
                    "Silva",
                    "ana.silva@exemplo.com",
                    Genero.Feminino,
                    new DateOnly(1990, 5, 20))
            ],
            1,
            10,
            1);

    private static PagedResult<NotificacaoResponse> ExemploPaginaNotificacoes() =>
        new(
            [
                new NotificacaoResponse(
                    1,
                    1,
                    "Ana Aniversariante",
                    "aniversariante.hoje@exemplo.com",
                    2026,
                    DataExemplo,
                    StatusNotificacao.Enviado,
                    1,
                    new DateTime(2026, 12, 10, 11, 0, 5, DateTimeKind.Utc),
                    null)
            ],
            1,
            10,
            1);
}
