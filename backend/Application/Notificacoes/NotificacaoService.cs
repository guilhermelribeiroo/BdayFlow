using BdayFlow.Application.Common;
using FluentValidation;

namespace BdayFlow.Application.Notificacoes;

public sealed class NotificacaoService
{
    private readonly INotificacaoRepository _notificacoes;
    private readonly IValidator<ListarNotificacoesQuery> _validador;

    public NotificacaoService(
        INotificacaoRepository notificacoes,
        IValidator<ListarNotificacoesQuery> validador)
    {
        _notificacoes = notificacoes;
        _validador = validador;
    }

    public async Task<PagedResult<NotificacaoResponse>> ListarAsync(
        ListarNotificacoesQuery query,
        CancellationToken cancellationToken = default)
    {
        await _validador.ValidateAndThrowAsync(query, cancellationToken);
        return await _notificacoes.ListarAsync(query, cancellationToken);
    }
}
