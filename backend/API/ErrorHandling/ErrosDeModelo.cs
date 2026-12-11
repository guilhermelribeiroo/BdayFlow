using Microsoft.AspNetCore.Mvc;

namespace BdayFlow.API.ErrorHandling;

/// <summary>
/// Resposta 400 para erros de binding (JSON malformado, valor de enum inválido, corpo ausente),
/// no mesmo formato dos erros de validação e com mensagens em português.
/// </summary>
internal static class ErrosDeModelo
{
    public const string CorpoObrigatorio = "O corpo da requisição é obrigatório.";
    public const string ValorInvalido = "Valor inválido ou em formato incorreto.";

    public static IActionResult CriarResposta(ActionContext contexto)
    {
        var erros = contexto.ModelState
            .Where(entrada => entrada.Value is { Errors.Count: > 0 })
            .GroupBy(entrada => ProblemasHttp.NomeDoCampo(entrada.Key))
            .ToDictionary(
                grupo => grupo.Key,
                grupo => grupo
                    .SelectMany(entrada => entrada.Value!.Errors)
                    .Select(erro => Traduzir(erro.ErrorMessage))
                    .Distinct()
                    .ToArray());

        var problema = ProblemasHttp.CriarValidacao(contexto.HttpContext, erros);

        return new ProblemaResult(problema);
    }

    /// <summary>
    /// Escreve o Problem Details diretamente, para o Content-Type ser sempre
    /// <c>application/problem+json</c>, sem depender da negociação de conteúdo do MVC.
    /// </summary>
    private sealed class ProblemaResult : IActionResult
    {
        private readonly ProblemDetails _problema;

        public ProblemaResult(ProblemDetails problema) => _problema = problema;

        public Task ExecuteResultAsync(ActionContext contexto) =>
            ProblemasHttp.EscreverAsync(contexto.HttpContext, _problema);
    }

    private static string Traduzir(string mensagem)
    {
        if (mensagem.Contains("non-empty request body", StringComparison.OrdinalIgnoreCase))
            return CorpoObrigatorio;

        if (mensagem.Contains("could not be converted", StringComparison.OrdinalIgnoreCase)
            || mensagem.Contains("is invalid", StringComparison.OrdinalIgnoreCase)
            || mensagem.Contains("JSON", StringComparison.Ordinal))
            return ValorInvalido;

        return mensagem;
    }
}
