using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Formatters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace BdayFlow.API.ErrorHandling;

/// <summary>
/// Resposta 400 para erros de binding (JSON malformado, valor de enum inválido, corpo ausente),
/// no mesmo formato dos erros de validação e com mensagens em português.
/// </summary>
internal static class ErrosDeModelo
{
    public const string CorpoObrigatorio = "O corpo da requisição é obrigatório.";
    public const string ValorInvalido = "Valor inválido ou em formato incorreto.";

    /// <summary>
    /// Troca as mensagens padrão do binding (em inglês) pelas versões em português.
    /// Assim o texto já nasce traduzido e não depende do runtime para ser reconhecido.
    /// </summary>
    public static void LocalizarMensagensDeBinding(DefaultModelBindingMessageProvider mensagens)
    {
        mensagens.SetMissingRequestBodyRequiredValueAccessor(() => CorpoObrigatorio);
        mensagens.SetMissingBindRequiredValueAccessor(campo => $"O campo '{campo}' é obrigatório.");
        mensagens.SetMissingKeyOrValueAccessor(() => "O valor é obrigatório.");
        mensagens.SetValueMustNotBeNullAccessor(campo => $"O campo '{campo}' é obrigatório.");
        mensagens.SetAttemptedValueIsInvalidAccessor(
            (valor, campo) => $"O valor '{valor}' é inválido para o campo '{campo}'.");
        mensagens.SetNonPropertyAttemptedValueIsInvalidAccessor(
            valor => $"O valor '{valor}' é inválido.");
        mensagens.SetUnknownValueIsInvalidAccessor(
            campo => $"O valor informado é inválido para o campo '{campo}'.");
        mensagens.SetNonPropertyUnknownValueIsInvalidAccessor(() => ValorInvalido);
        mensagens.SetValueIsInvalidAccessor(valor => $"O valor '{valor}' é inválido.");
        mensagens.SetValueMustBeANumberAccessor(
            campo => $"O campo '{campo}' deve ser numérico.");
        mensagens.SetNonPropertyValueMustBeANumberAccessor(
            () => "O valor deve ser numérico.");
    }

    public static IActionResult CriarResposta(ActionContext contexto)
    {
        var erros = contexto.ModelState
            .Where(entrada => entrada.Value is { Errors.Count: > 0 })
            .GroupBy(entrada => ProblemasHttp.NomeDoCampo(entrada.Key))
            .ToDictionary(
                grupo => grupo.Key,
                grupo => grupo
                    .SelectMany(entrada => entrada.Value!.Errors)
                    .Select(Traduzir)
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

    /// <summary>
    /// O tipo de exceção indica a categoria do erro de leitura: erros de JSON usam a
    /// mensagem genérica em português, e os demais erros de binding já chegam traduzidos
    /// pelo provedor de mensagens configurado em <see cref="LocalizarMensagensDeBinding"/>.
    /// </summary>
    private static string Traduzir(ModelError erro) =>
        erro.Exception is JsonException or InputFormatterException
            ? ValorInvalido
            : string.IsNullOrWhiteSpace(erro.ErrorMessage)
                ? ValorInvalido
                : erro.ErrorMessage;
}
