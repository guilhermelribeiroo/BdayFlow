using Microsoft.AspNetCore.Mvc;

namespace BdayFlow.API.ErrorHandling;

/// <summary>
/// Monta as respostas de erro no formato Problem Details (RFC 9457), o único formato
/// de erro da API: status, título, detalhe, instância, traceId e, na validação, os campos.
/// </summary>
internal static class ProblemasHttp
{
    public const string ContentType = "application/problem+json";

    private const string ExtensaoTraceId = "traceId";

    public static ProblemDetails Criar(HttpContext contexto, int status, string titulo, string detalhe)
    {
        var problema = new ProblemDetails
        {
            Status = status,
            Title = titulo,
            Detail = detalhe,
            Instance = contexto.Request.Path
        };

        problema.Extensions[ExtensaoTraceId] = contexto.TraceIdentifier;
        return problema;
    }

    public static ValidationProblemDetails CriarValidacao(
        HttpContext contexto,
        IDictionary<string, string[]> erros,
        int statusCode = StatusCodes.Status400BadRequest,
        string? titulo = null,
        string? detalhe = null)
    {
        var problema = new ValidationProblemDetails(erros)
        {
            Status = statusCode,
            Title = titulo ?? "Dados de entrada inválidos",
            Detail = detalhe ?? "Um ou mais campos são inválidos. Corrija os erros indicados e tente novamente.",
            Instance = contexto.Request.Path
        };

        problema.Extensions[ExtensaoTraceId] = contexto.TraceIdentifier;
        return problema;
    }

    /// <summary>
    /// Traduz os Problem Details gerados pelo próprio framework (rota inexistente,
    /// método não permitido etc.) para o mesmo padrão das demais respostas.
    /// O título é sempre normalizado a partir do status; o detalhe só é preenchido
    /// quando o framework não trouxe um (para não descartar detalhes úteis).
    /// </summary>
    public static void Traduzir(ProblemDetailsContext contexto)
    {
        var problema = contexto.ProblemDetails;

        problema.Instance ??= contexto.HttpContext.Request.Path;
        problema.Extensions[ExtensaoTraceId] = contexto.HttpContext.TraceIdentifier;

        if (ObterTraducao(problema.Status) is { } traducao)
        {
            problema.Title = traducao.Titulo;
            problema.Detail ??= traducao.Detalhe;
        }
        else
        {
            problema.Title ??= "Erro inesperado";
            problema.Detail ??= "Ocorreu um erro inesperado.";
        }
    }

    private static (string Titulo, string Detalhe)? ObterTraducao(int? status) => status switch
    {
        StatusCodes.Status400BadRequest =>
            ("Requisição inválida", "A requisição está malformada ou incompleta."),
        StatusCodes.Status401Unauthorized =>
            ("Não autenticado", "É necessário autenticar-se para acessar este recurso."),
        StatusCodes.Status403Forbidden =>
            ("Acesso negado", "Você não tem permissão para acessar este recurso."),
        StatusCodes.Status404NotFound =>
            ("Recurso não encontrado", "O recurso solicitado não existe."),
        StatusCodes.Status405MethodNotAllowed =>
            ("Método não permitido", "O método HTTP não é permitido para este recurso."),
        StatusCodes.Status406NotAcceptable =>
            ("Formato não aceito", "A API responde apenas em JSON."),
        StatusCodes.Status408RequestTimeout =>
            ("Tempo esgotado", "A requisição não foi concluída dentro do tempo esperado."),
        StatusCodes.Status409Conflict =>
            ("Conflito", "A requisição conflita com o estado atual do recurso."),
        StatusCodes.Status413PayloadTooLarge =>
            ("Conteúdo muito grande", "O corpo da requisição excede o tamanho permitido."),
        StatusCodes.Status415UnsupportedMediaType =>
            ("Tipo de conteúdo não suportado", "Envie o corpo da requisição como application/json."),
        StatusCodes.Status422UnprocessableEntity =>
            ("Regra de negócio violada", "A requisição é válida, mas viola uma regra de negócio."),
        StatusCodes.Status429TooManyRequests =>
            ("Muitas requisições", "Aguarde antes de tentar novamente."),
        StatusCodes.Status500InternalServerError =>
            ("Erro interno", "Ocorreu um erro inesperado. Se o problema persistir, informe o traceId ao suporte."),
        StatusCodes.Status502BadGateway =>
            ("Falha no gateway", "Um serviço dependente retornou uma resposta inválida."),
        StatusCodes.Status503ServiceUnavailable =>
            ("Serviço indisponível", "O serviço está temporariamente indisponível. Tente novamente em instantes."),
        StatusCodes.Status504GatewayTimeout =>
            ("Tempo esgotado no gateway", "Um serviço dependente demorou demais para responder."),
        _ => null
    };

    public static Task EscreverAsync(
        HttpContext contexto,
        ProblemDetails problema,
        CancellationToken cancellationToken = default)
    {
        contexto.Response.StatusCode = problema.Status ?? StatusCodes.Status500InternalServerError;

        // Passa o tipo concreto para que ValidationProblemDetails serialize o campo "errors".
        return contexto.Response.WriteAsJsonAsync(
            problema,
            problema.GetType(),
            options: null,
            contentType: ContentType,
            cancellationToken: cancellationToken);
    }

    /// <summary>
    /// Converte o caminho de uma propriedade para o formato do JSON, usando a mesma
    /// política de nomes da serialização (camelCase):
    /// <c>Enderecos[0].Cep</c> e <c>$.enderecos[0].cep</c> viram <c>enderecos[0].cep</c>.
    /// </summary>
    public static string NomeDoCampo(string? caminho)
    {
        if (string.IsNullOrWhiteSpace(caminho) || caminho == "$")
            return "corpo";

        if (caminho.StartsWith("$.", StringComparison.Ordinal))
            caminho = caminho[2..];

        return string.Join('.', caminho.Split('.').Select(ConverterSegmento));
    }

    private static string ConverterSegmento(string segmento)
    {
        var colchete = segmento.IndexOf('[');
        var nome = colchete < 0 ? segmento : segmento[..colchete];
        var sufixo = colchete < 0 ? string.Empty : segmento[colchete..];

        return OpcoesJson.NomeDePropriedade.ConvertName(nome) + sufixo;
    }
}
