using BdayFlow.Application.Common;
using BdayFlow.Application.Notificacoes;
using BdayFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BdayFlow.Infrastructure.Persistence.Repositories;

internal sealed class NotificacaoRepository : INotificacaoRepository
{
    private readonly ApplicationDbContext _db;

    public NotificacaoRepository(ApplicationDbContext db) => _db = db;

    public async Task<PagedResult<NotificacaoResponse>> ListarAsync(
        ListarNotificacoesQuery query,
        CancellationToken cancellationToken = default)
    {
        IQueryable<NotificacaoAniversario> notificacoes = _db.Notificacoes
            .AsNoTracking()
            .Include(n => n.Usuario);

        if (query.Status is { } status)
            notificacoes = notificacoes.Where(n => n.Status == status);

        if (query.Data is { } data)
            notificacoes = notificacoes.Where(n => n.DataReferencia == data);

        var total = await notificacoes.CountAsync(cancellationToken);
        var pagina = await notificacoes
            .OrderByDescending(n => n.Ano)
            .ThenBy(n => n.Usuario.Nome)
            .ThenBy(n => n.Id)
            .Skip((query.Pagina - 1) * query.TamanhoPagina)
            .Take(query.TamanhoPagina)
            .ToListAsync(cancellationToken);

        var itens = pagina.Select(n =>
        {
            return new NotificacaoResponse(
                n.Id,
                n.UsuarioId,
                $"{n.Usuario.Nome} {n.Usuario.Sobrenome}",
                n.Usuario.Email,
                n.Ano,
                n.DataReferencia,
                n.Status,
                n.Tentativas,
                n.DataEnvio,
                n.Erro);
        }).ToList();

        return new PagedResult<NotificacaoResponse>(
            itens, query.Pagina, query.TamanhoPagina, total);
    }
}
