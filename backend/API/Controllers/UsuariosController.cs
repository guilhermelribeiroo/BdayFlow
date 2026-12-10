using BdayFlow.Application.Common;
using BdayFlow.Application.Enderecos;
using BdayFlow.Application.Usuarios;
using Microsoft.AspNetCore.Mvc;

namespace BdayFlow.API.Controllers;

/// <summary>Cadastro, consulta e manutenção de usuários e seus endereços.</summary>
[ApiController]
[Route("api/v1/usuarios")]
[Produces("application/json")]
public class UsuariosController : ControllerBase
{
    private readonly UsuarioService _service;

    public UsuariosController(UsuarioService service) => _service = service;

    /// <summary>Lista usuários com paginação e filtros opcionais.</summary>
    /// <response code="200">Página de usuários retornada com sucesso.</response>
    /// <response code="400">Parâmetros de consulta inválidos.</response>
    /// <response code="500">Erro inesperado.</response>
    [HttpGet]
    [ProducesResponseType<PagedResult<UsuarioResumo>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<PagedResult<UsuarioResumo>>> Listar(
        [FromQuery] ListarUsuariosQuery query,
        CancellationToken cancellationToken) =>
        await _service.ListarAsync(query, cancellationToken);

    /// <summary>Cadastra um usuário com ao menos um endereço.</summary>
    /// <remarks>
    /// O e-mail deve ser único (sem diferenciar maiúsculas de minúsculas). O CEP é enviado com
    /// 8 dígitos, sem máscara. Com mais de um endereço, exatamente um deve ter <c>principal</c> verdadeiro.
    ///
    /// Exemplo:
    ///
    ///     {
    ///       "nome": "Ana",
    ///       "sobrenome": "Silva",
    ///       "email": "ana.silva@exemplo.com",
    ///       "genero": "Feminino",
    ///       "dataNascimento": "1990-05-20",
    ///       "enderecos": [
    ///         {
    ///           "cep": "89010000",
    ///           "logradouro": "Rua XV de Novembro",
    ///           "numero": "100",
    ///           "complemento": "Sala 2",
    ///           "bairro": "Centro",
    ///           "cidade": "Blumenau",
    ///           "uf": "SC",
    ///           "principal": true
    ///         }
    ///       ]
    ///     }
    /// </remarks>
    /// <response code="201">Usuário criado. O cabeçalho Location aponta para o recurso.</response>
    /// <response code="400">Dados de entrada inválidos (lista de campos e mensagens em errors).</response>
    /// <response code="409">Já existe um usuário com este e-mail.</response>
    /// <response code="422">Regra de negócio violada.</response>
    /// <response code="500">Erro inesperado.</response>
    [HttpPost]
    [ProducesResponseType<UsuarioResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<UsuarioResponse>> Criar(
        [FromBody] CriarUsuarioRequest request,
        CancellationToken cancellationToken)
    {
        var usuario = await _service.CriarAsync(request, cancellationToken);

        return CreatedAtAction(nameof(ObterPorId), new { id = usuario.Id }, usuario);
    }

    /// <summary>Obtém um usuário e seus endereços.</summary>
    /// <param name="id">Identificador do usuário.</param>
    /// <param name="cancellationToken">Token de cancelamento da requisição.</param>
    /// <response code="200">Usuário encontrado.</response>
    /// <response code="404">Usuário não encontrado.</response>
    /// <response code="500">Erro inesperado.</response>
    [HttpGet("{id:long}")]
    [ProducesResponseType<UsuarioResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<UsuarioResponse>> ObterPorId(
        long id,
        CancellationToken cancellationToken) =>
        await _service.ObterPorIdAsync(id, cancellationToken);

    /// <summary>Atualiza os dados pessoais de um usuário, sem alterar seus endereços.</summary>
    /// <param name="id">Identificador do usuário.</param>
    /// <param name="request">Novos dados pessoais do usuário.</param>
    /// <param name="cancellationToken">Token de cancelamento da requisição.</param>
    /// <response code="200">Usuário atualizado com sucesso.</response>
    /// <response code="400">Dados de entrada inválidos.</response>
    /// <response code="404">Usuário não encontrado.</response>
    /// <response code="409">Já existe outro usuário com este e-mail.</response>
    /// <response code="422">Regra de negócio violada.</response>
    /// <response code="500">Erro inesperado.</response>
    [HttpPut("{id:long}")]
    [ProducesResponseType<UsuarioResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<UsuarioResponse>> Atualizar(
        long id,
        [FromBody] AtualizarUsuarioRequest request,
        CancellationToken cancellationToken) =>
        await _service.AtualizarAsync(id, request, cancellationToken);

    /// <summary>Remove um usuário, seus endereços e seu histórico de notificações.</summary>
    /// <param name="id">Identificador do usuário.</param>
    /// <param name="cancellationToken">Token de cancelamento da requisição.</param>
    /// <response code="204">Usuário removido com sucesso.</response>
    /// <response code="404">Usuário não encontrado.</response>
    /// <response code="500">Erro inesperado.</response>
    [HttpDelete("{id:long}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Remover(long id, CancellationToken cancellationToken)
    {
        await _service.RemoverAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// Adiciona um endereço ao usuário.
    /// O cabeçalho Location aponta para o recurso do usuário, que agrega seus endereços.
    /// </summary>
    /// <param name="id">Identificador do usuário.</param>
    /// <param name="request">Dados do endereço a adicionar.</param>
    /// <param name="cancellationToken">Token de cancelamento da requisição.</param>
    /// <response code="201">Endereço criado com sucesso.</response>
    /// <response code="400">Dados de entrada inválidos.</response>
    /// <response code="404">Usuário não encontrado.</response>
    /// <response code="422">Regra de negócio violada.</response>
    /// <response code="500">Erro inesperado.</response>
    [HttpPost("{id:long}/enderecos")]
    [ProducesResponseType<EnderecoResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<EnderecoResponse>> AdicionarEndereco(
        long id,
        [FromBody] CriarEnderecoRequest request,
        CancellationToken cancellationToken)
    {
        var endereco = await _service.AdicionarEnderecoAsync(id, request, cancellationToken);
        return CreatedAtAction(nameof(ObterPorId), new { id }, endereco);
    }

    /// <summary>Atualiza um endereço pertencente ao usuário.</summary>
    /// <param name="id">Identificador do usuário.</param>
    /// <param name="enderecoId">Identificador do endereço.</param>
    /// <param name="request">Novos dados do endereço.</param>
    /// <param name="cancellationToken">Token de cancelamento da requisição.</param>
    /// <response code="200">Endereço atualizado com sucesso.</response>
    /// <response code="400">Dados de entrada inválidos.</response>
    /// <response code="404">Usuário ou endereço não encontrado.</response>
    /// <response code="422">Regra de negócio violada.</response>
    /// <response code="500">Erro inesperado.</response>
    [HttpPut("{id:long}/enderecos/{enderecoId:long}")]
    [ProducesResponseType<EnderecoResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<EnderecoResponse>> AtualizarEndereco(
        long id,
        long enderecoId,
        [FromBody] CriarEnderecoRequest request,
        CancellationToken cancellationToken) =>
        await _service.AtualizarEnderecoAsync(id, enderecoId, request, cancellationToken);

    /// <summary>Remove um endereço. O usuário deve manter ao menos um endereço.</summary>
    /// <param name="id">Identificador do usuário.</param>
    /// <param name="enderecoId">Identificador do endereço.</param>
    /// <param name="cancellationToken">Token de cancelamento da requisição.</param>
    /// <response code="204">Endereço removido com sucesso.</response>
    /// <response code="404">Usuário ou endereço não encontrado.</response>
    /// <response code="422">Regra de negócio violada (por exemplo, único endereço ou principal).</response>
    /// <response code="500">Erro inesperado.</response>
    [HttpDelete("{id:long}/enderecos/{enderecoId:long}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> RemoverEndereco(
        long id,
        long enderecoId,
        CancellationToken cancellationToken)
    {
        await _service.RemoverEnderecoAsync(id, enderecoId, cancellationToken);
        return NoContent();
    }
}
