using BdayFlow.Application.Enderecos;
using BdayFlow.Domain.Exceptions;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.HttpResults;

namespace BdayFlow.API.ErrorHandling;

/// <summary>
/// Converte exceções em respostas Problem Details:
/// 400 validação, 404 não encontrado, 409 conflito, 422 regra de negócio e 500 inesperado.
/// </summary>
public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) => _logger = logger;

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (httpContext.Response.HasStarted)
            return false;

        // Os tipos específicos vêm antes de DomainException, que é a base de 404 e 409.
        var problema = exception switch
        {
            ValidationException validacao => ProblemasHttp.CriarValidacao(httpContext, AgruparErros(validacao)),

            NaoEncontradoException => ProblemasHttp.Criar(
                httpContext, StatusCodes.Status404NotFound, "Recurso não encontrado", exception.Message),

            ConsultaCepIndisponivelException => ProblemasHttp.Criar(
                httpContext, StatusCodes.Status502BadGateway, "Falha no gateway",
                ConsultaCepIndisponivelException.Mensagem),

            ConflitoException conflito when conflito.Campo is { } campo => ProblemasHttp.CriarValidacao(
                httpContext,
                new Dictionary<string, string[]> { [campo] = [conflito.Message] },
                StatusCodes.Status409Conflict,
                "Conflito",
                conflito.Message),

            ConflitoException => ProblemasHttp.Criar(
                httpContext, StatusCodes.Status409Conflict, "Conflito", exception.Message),

            DomainException => ProblemasHttp.Criar(
                httpContext, StatusCodes.Status422UnprocessableEntity, "Regra de negócio violada", exception.Message),

            BadHttpRequestException => ProblemasHttp.Criar(
                httpContext, StatusCodes.Status400BadRequest, "Requisição inválida",
                "A requisição está malformada ou incompleta."),

            _ => ProblemasHttp.Criar(
                httpContext, StatusCodes.Status500InternalServerError, "Erro interno",
                "Ocorreu um erro inesperado. Se o problema persistir, informe o traceId ao suporte.")
        };

        if (problema.Status == StatusCodes.Status500InternalServerError)
        {
            // Detalhes técnicos só no log; nunca na resposta.
            _logger.LogError(exception, "Erro não tratado na requisição {Metodo} {Caminho}.",
                httpContext.Request.Method, httpContext.Request.Path);
        }
        else if (exception is ConsultaCepIndisponivelException)
        {
            _logger.LogWarning(exception, "Serviço externo de CEP indisponível na requisição {Metodo} {Caminho}.",
                httpContext.Request.Method, httpContext.Request.Path);
        }
        else
        {
            _logger.LogInformation("Requisição {Metodo} {Caminho} respondida com {Status}: {Mensagem}",
                httpContext.Request.Method, httpContext.Request.Path, problema.Status, exception.Message);
        }

        await ProblemasHttp.EscreverAsync(httpContext, problema, cancellationToken);
        return true;
    }

    private static Dictionary<string, string[]> AgruparErros(ValidationException validacao) =>
        validacao.Errors
            .GroupBy(erro => ProblemasHttp.NomeDoCampo(erro.PropertyName))
            .ToDictionary(
                grupo => grupo.Key,
                grupo => grupo.Select(erro => erro.ErrorMessage).Distinct().ToArray());
}
