using BdayFlow.Application.Common;
using BdayFlow.Application.Usuarios;
using BdayFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BdayFlow.Infrastructure.Persistence.Repositories;

internal sealed class UsuarioRepository : IUsuarioRepository
{
    private readonly ApplicationDbContext _db;

    public UsuarioRepository(ApplicationDbContext db) => _db = db;

    public Task<bool> EmailJaCadastradoAsync(
        string emailNormalizado,
        CancellationToken cancellationToken = default) =>
        _db.Usuarios.AnyAsync(u => u.Email == emailNormalizado, cancellationToken);

    public Task<bool> EmailJaCadastradoPorOutroUsuarioAsync(
        string emailNormalizado,
        long usuarioId,
        CancellationToken cancellationToken = default) =>
        _db.Usuarios.AnyAsync(
            u => u.Id != usuarioId && u.Email == emailNormalizado,
            cancellationToken);

    public async Task AdicionarAsync(Usuario usuario, CancellationToken cancellationToken = default) =>
        await _db.Usuarios.AddAsync(usuario, cancellationToken);

    public Task<Usuario?> ObterPorIdAsync(long id, CancellationToken cancellationToken = default) =>
        _db.Usuarios
            .AsNoTracking()
            .Include(u => u.Enderecos)
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

    public Task<Usuario?> ObterParaAtualizacaoAsync(
        long id,
        CancellationToken cancellationToken = default) =>
        _db.Usuarios
            .Include(u => u.Enderecos)
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

    public Task RemoverAsync(Usuario usuario, CancellationToken cancellationToken = default)
    {
        _db.Usuarios.Remove(usuario);
        return Task.CompletedTask;
    }

    public async Task<PagedResult<UsuarioResumo>> ListarAsync(
        ListarUsuariosQuery query,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Usuario> usuarios = _db.Usuarios.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Nome))
        {
            var termos = query.Nome.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var termo in termos)
            {
                var padrao = $"%{EscaparLike(termo)}%";
                usuarios = usuarios.Where(u =>
                    EF.Functions.ILike(u.Nome, padrao, "\\")
                    || EF.Functions.ILike(u.Sobrenome, padrao, "\\"));
            }
        }

        if (!string.IsNullOrWhiteSpace(query.Email))
        {
            var padrao = $"%{EscaparLike(query.Email.Trim())}%";
            usuarios = usuarios.Where(u => EF.Functions.ILike(u.Email, padrao, "\\"));
        }

        if (query.Genero is { } genero)
            usuarios = usuarios.Where(u => u.Genero == genero);

        if (query.MesAniversario is { } mes)
            usuarios = usuarios.Where(u => u.DataNascimento.Month == mes);

        var total = await usuarios.CountAsync(cancellationToken);
        var itens = await usuarios
            .OrderBy(u => u.Nome)
            .ThenBy(u => u.Sobrenome)
            .ThenBy(u => u.Id)
            .Skip((query.Pagina - 1) * query.TamanhoPagina)
            .Take(query.TamanhoPagina)
            .Select(u => new UsuarioResumo(
                u.Id,
                u.Nome,
                u.Sobrenome,
                u.Email,
                u.Genero,
                u.DataNascimento))
            .ToListAsync(cancellationToken);

        return new PagedResult<UsuarioResumo>(
            itens, query.Pagina, query.TamanhoPagina, total);
    }

    private static string EscaparLike(string valor) =>
        valor
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
}
