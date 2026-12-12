using BdayFlow.Application.Enderecos;
using Microsoft.AspNetCore.Mvc;

namespace BdayFlow.API.Controllers;

/// <summary>Consulta de endereço por CEP, com cache no backend.</summary>
[ApiController]
[Route("api/v1/ceps")]
[Produces("application/json")]
public sealed class CepsController(CepService service) : ControllerBase
{
    /// <summary>Busca logradouro, bairro, cidade e UF a partir do CEP.</summary>
    /// <param name="cep">CEP com 8 dígitos, com ou sem máscara.</param>
    /// <param name="cancellationToken">Token de cancelamento da requisição.</param>
    /// <response code="200">CEP encontrado.</response>
    /// <response code="400">CEP inválido.</response>
    /// <response code="404">CEP não encontrado.</response>
    /// <response code="502">Serviço externo de CEP indisponível.</response>
    /// <response code="500">Erro inesperado.</response>
    [HttpGet("{cep}")]
    [ProducesResponseType<EnderecoPorCepResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<EnderecoPorCepResponse>> Buscar(
        string cep,
        CancellationToken cancellationToken) =>
        await service.BuscarAsync(new BuscarEnderecoPorCepQuery(cep), cancellationToken);
}
