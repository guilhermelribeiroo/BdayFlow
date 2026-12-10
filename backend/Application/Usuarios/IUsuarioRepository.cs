using BdayFlow.Application.Common;
using BdayFlow.Domain.Entities;

namespace BdayFlow.Application.Usuarios;

public interface IUsuarioRepository
{
    /// <param name="emailNormalizado">E-mail já em minúsculas, como o domínio o grava.</param>
    Task<bool> EmailJaCadastradoAsync(string emailNormalizado, CancellationToken cancellationToken = default);

    Task<bool> EmailJaCadastradoPorOutroUsuarioAsync(
        string emailNormalizado,
        long usuarioId,
        CancellationToken cancellationToken = default);

    Task AdicionarAsync(Usuario usuario, CancellationToken cancellationToken = default);

    /// <summary>Consulta somente leitura, já com os endereços. Devolve null se não existir.</summary>
    Task<Usuario?> ObterPorIdAsync(long id, CancellationToken cancellationToken = default);

    Task<Usuario?> ObterParaAtualizacaoAsync(long id, CancellationToken cancellationToken = default);

    Task RemoverAsync(Usuario usuario, CancellationToken cancellationToken = default);

    Task<PagedResult<UsuarioResumo>> ListarAsync(
        ListarUsuariosQuery query,
        CancellationToken cancellationToken = default);
}
