using BdayFlow.Application.Rotinas;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace BdayFlow.API.Controllers;

[ApiController]
[Route("api/v1/rotinas/aniversariantes/execucoes")]
[Produces("application/json")]
public sealed class RotinasController : ControllerBase
{
    private readonly IExecucaoRotinaPublisher _publisher;
    private readonly TimeProvider _relogio;

    public RotinasController(IExecucaoRotinaPublisher publisher, TimeProvider relogio)
    {
        _publisher = publisher;
        _relogio = relogio;
    }

    /// <summary>Enfileira a rotina de aniversariantes para a data informada ou para hoje.</summary>
    /// <response code="202">A execução foi publicada na fila.</response>
    /// <response code="400">Corpo da requisição inválido.</response>
    /// <response code="500">Erro inesperado.</response>
    [HttpPost]
    [ProducesResponseType<ExecutarRotinaResponse>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Executar(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ExecutarRotinaRequest? request,
        CancellationToken cancellationToken)
    {
        var data = request?.Data
            ?? DateOnly.FromDateTime(_relogio.GetLocalNow().DateTime);

        await _publisher.PublicarAsync(data, cancellationToken);
        return Accepted(new ExecutarRotinaResponse(data));
    }
}

public sealed record ExecutarRotinaRequest(DateOnly? Data);
