using BdayFlow.Application.Common;

namespace BdayFlow.Application.Notificacoes;

public interface INotificacaoRepository
{
    Task<PagedResult<NotificacaoResponse>> ListarAsync(
        ListarNotificacoesQuery query,
        CancellationToken cancellationToken = default);
}
