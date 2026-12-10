using BdayFlow.Application.Abstractions;
using BdayFlow.Domain.Entities;
using BdayFlow.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BdayFlow.Infrastructure.Persistence;

internal sealed class UnidadeDeTrabalho : IUnitOfWork
{
    private const string IndiceEmailUnico = "ux_usuarios_email";

    private readonly ApplicationDbContext _db;

    public UnidadeDeTrabalho(ApplicationDbContext db) => _db = db;

    public async Task SalvarAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _db.ChangeTracker.DetectChanges();

            // O índice único parcial ux_enderecos_usuario_principal permite no máximo um principal.
            // Como o EF Core não garante a ordem entre UPDATEs, rebaixamos no banco antes de salvar
            // para evitar violação transitória ao promover um endereço de id menor.
            var usuariosPromovendoPrincipal = _db.ChangeTracker.Entries<Endereco>()
                .Where(e =>
                    e.Entity.Principal
                    && (e.State == EntityState.Added
                        || (e.State == EntityState.Modified && e.Property(p => p.Principal).IsModified)))
                .Select(e => e.Entity.UsuarioId)
                .Where(usuarioId => usuarioId > 0)
                .Distinct()
                .ToList();

            if (usuariosPromovendoPrincipal.Count > 0 && _db.Database.IsRelational())
            {
                var transacaoPropria = _db.Database.CurrentTransaction is null
                    ? await _db.Database.BeginTransactionAsync(cancellationToken)
                    : null;

                try
                {
                    await _db.Enderecos
                        .Where(e => usuariosPromovendoPrincipal.Contains(e.UsuarioId) && e.Principal)
                        .ExecuteUpdateAsync(s => s.SetProperty(e => e.Principal, false), cancellationToken);

                    await _db.SaveChangesAsync(cancellationToken);

                    if (transacaoPropria is not null)
                        await transacaoPropria.CommitAsync(cancellationToken);
                }
                finally
                {
                    if (transacaoPropria is not null)
                        await transacaoPropria.DisposeAsync();
                }

                return;
            }

            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException excecao)
            when (excecao.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } erro)
        {
            // Duas requisições simultâneas com o mesmo e-mail passam pela checagem prévia;
            // o índice único do banco é quem decide, e vira 409 como qualquer outro conflito.
            throw erro.ConstraintName == IndiceEmailUnico
                ? ConflitoException.EmailJaCadastrado()
                : new ConflitoException("A operação conflita com o estado atual do recurso.");
        }
    }
}
