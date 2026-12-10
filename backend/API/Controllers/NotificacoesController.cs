using BdayFlow.Application.Common;
using BdayFlow.Application.Notificacoes;
using Microsoft.AspNetCore.Mvc;

namespace BdayFlow.API.Controllers;

[ApiController]
[Route("api/v1/notificacoes")]
[Produces("application/json")]
public sealed class NotificacoesController : ControllerBase
{
    private readonly NotificacaoService _service;

    public NotificacoesController(NotificacaoService service) => _service = service;

    /// <summary>Lista o histórico paginado de notificações, filtrado por data e status.</summary>
    /// <response code="200">Página de notificações retornada com sucesso.</response>
    /// <response code="400">Parâmetros de consulta inválidos.</response>
    /// <response code="500">Erro inesperado.</response>
    [HttpGet]
    [ProducesResponseType<PagedResult<NotificacaoResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<PagedResult<NotificacaoResponse>>> Listar(
        [FromQuery] ListarNotificacoesQuery query,
        CancellationToken cancellationToken) =>
        await _service.ListarAsync(query, cancellationToken);
}
