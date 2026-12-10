using Microsoft.AspNetCore.Mvc;

namespace BdayFlow.API.ErrorHandling;

/// <summary>
/// Monta as respostas de erro no formato Problem Details (RFC 9457), o único formato
/// de erro da API: status, título, detalhe, instância, traceId e, na validação, os campos.
/// </summary>
internal static class ProblemasHttp
{
    public const string ContentType = "application/problem+json";

    public static ProblemDetails Criar(HttpContext contexto, int status, string titulo, string detalhe)
    {
        var problema = new ProblemDetails
        {
            Status = status,
            Title = titulo,
            Detail = detalhe,
            Instance = contexto.Request.Path
        };

        problema.Extensions["traceId"] = contexto.TraceIdentifier;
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

        problema.Extensions["traceId"] = contexto.TraceIdentifier;
        return problema;
    }

    /// <summary>
    /// Traduz os Problem Details gerados pelo próprio framework (rota inexistente,
    /// método não permitido etc.) para o mesmo padrão das demais respostas.
    /// </summary>
    public static void Traduzir(ProblemDetailsContext contexto)
    {
        var problema = contexto.ProblemDetails;

        problema.Instance ??= contexto.HttpContext.Request.Path;
        problema.Extensions["traceId"] = contexto.HttpContext.TraceIdentifier;

        (string Titulo, string Detalhe)? traducao = problema.Status switch
        {
            StatusCodes.Status400BadRequest => ("Requisição inválida", "A requisição está malformada ou incompleta."),
            StatusCodes.Status404NotFound => ("Recurso não encontrado", "O recurso solicitado não existe."),
            StatusCodes.Status405MethodNotAllowed => ("Método não permitido", "O método HTTP não é permitido para este recurso."),
            StatusCodes.Status406NotAcceptable => ("Formato não aceito", "A API responde apenas em JSON."),
            StatusCodes.Status415UnsupportedMediaType => ("Tipo de conteúdo não suportado", "Envie o corpo da requisição como application/json."),
            _ => null
        };

        if (traducao is { } t && problema.Detail is null)
        {
            problema.Title = t.Titulo;
            problema.Detail = t.Detalhe;
        }
    }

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
    /// Converte o caminho de uma propriedade para o formato do JSON:
    /// <c>Enderecos[0].Cep</c> e <c>$.enderecos[0].cep</c> viram <c>enderecos[0].cep</c>.
    /// </summary>
    public static string NomeDoCampo(string? caminho)
    {
        if (string.IsNullOrWhiteSpace(caminho) || caminho == "$")
            return "corpo";

        if (caminho.StartsWith("$.", StringComparison.Ordinal))
            caminho = caminho[2..];

        var segmentos = caminho.Split('.')
            .Select(s => s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s[1..]);

        return string.Join('.', segmentos);
    }
}
