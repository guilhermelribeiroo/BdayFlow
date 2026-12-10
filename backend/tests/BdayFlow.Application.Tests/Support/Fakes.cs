using System.Reflection;
using BdayFlow.Application.Abstractions;
using BdayFlow.Application.Common;
using BdayFlow.Application.Enderecos;
using BdayFlow.Application.Usuarios;
using BdayFlow.Domain.Entities;
using BdayFlow.Domain.Enums;

namespace BdayFlow.Application.Tests.Support;

/// <summary>Repositório em memória que atribui Ids como o banco faria.</summary>
public sealed class RepositorioEmMemoria : IUsuarioRepository, IUnitOfWork
{
    private readonly List<Usuario> _salvos = new();
    private readonly List<Usuario> _pendentes = new();
    private long _proximoId = 1;

    public IReadOnlyList<Usuario> Salvos => _salvos;
    public int Salvamentos { get; private set; }

    public Task<bool> EmailJaCadastradoAsync(string emailNormalizado, CancellationToken cancellationToken = default) =>
        Task.FromResult(_salvos.Any(u => u.Email == emailNormalizado));

    public Task<bool> EmailJaCadastradoPorOutroUsuarioAsync(
        string emailNormalizado,
        long usuarioId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(_salvos.Any(u => u.Id != usuarioId && u.Email == emailNormalizado));

    public Task AdicionarAsync(Usuario usuario, CancellationToken cancellationToken = default)
    {
        _pendentes.Add(usuario);
        return Task.CompletedTask;
    }

    public Task<Usuario?> ObterPorIdAsync(long id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_salvos.FirstOrDefault(u => u.Id == id));

    public Task<Usuario?> ObterParaAtualizacaoAsync(long id, CancellationToken cancellationToken = default) =>
        ObterPorIdAsync(id, cancellationToken);

    public Task RemoverAsync(Usuario usuario, CancellationToken cancellationToken = default)
    {
        _salvos.Remove(usuario);
        return Task.CompletedTask;
    }

    public Task<PagedResult<UsuarioResumo>> ListarAsync(
        ListarUsuariosQuery query,
        CancellationToken cancellationToken = default)
    {
        IEnumerable<Usuario> encontrados = _salvos;

        if (!string.IsNullOrWhiteSpace(query.Nome))
        {
            foreach (var termo in query.Nome.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                encontrados = encontrados.Where(u =>
                    u.Nome.Contains(termo, StringComparison.OrdinalIgnoreCase)
                    || u.Sobrenome.Contains(termo, StringComparison.OrdinalIgnoreCase));
            }
        }

        if (!string.IsNullOrWhiteSpace(query.Email))
            encontrados = encontrados.Where(u => u.Email.Contains(query.Email, StringComparison.OrdinalIgnoreCase));
        if (query.Genero is { } genero)
            encontrados = encontrados.Where(u => u.Genero == genero);
        if (query.MesAniversario is { } mes)
            encontrados = encontrados.Where(u => u.DataNascimento.Month == mes);

        var lista = encontrados
            .OrderBy(u => u.Nome)
            .ThenBy(u => u.Sobrenome)
            .ToList();
        var itens = lista
            .Skip((query.Pagina - 1) * query.TamanhoPagina)
            .Take(query.TamanhoPagina)
            .Select(u => new UsuarioResumo(
                u.Id,
                u.Nome,
                u.Sobrenome,
                u.Email,
                u.Genero,
                u.DataNascimento))
            .ToList();

        return Task.FromResult(new PagedResult<UsuarioResumo>(
            itens, query.Pagina, query.TamanhoPagina, lista.Count));
    }

    public Task SalvarAsync(CancellationToken cancellationToken = default)
    {
        foreach (var usuario in _pendentes)
        {
            Atribuir(usuario, _proximoId++);
            foreach (var endereco in usuario.Enderecos)
                Atribuir(endereco, _proximoId++);

            _salvos.Add(usuario);
        }

        _pendentes.Clear();

        foreach (var endereco in _salvos.SelectMany(u => u.Enderecos).Where(e => e.Id == 0))
            Atribuir(endereco, _proximoId++);

        Salvamentos++;
        return Task.CompletedTask;
    }

    private static void Atribuir(BaseEntity entidade, long id) =>
        typeof(BaseEntity).GetProperty(nameof(BaseEntity.Id), BindingFlags.Instance | BindingFlags.Public)!
            .SetValue(entidade, id);
}

internal static class Requests
{
    public static CriarEnderecoRequest Endereco(
        bool principal = true,
        string cep = "89010000",
        string numero = "100",
        string uf = "SC") =>
        new(cep, "Rua XV de Novembro", numero, "Sala 2", "Centro", "Blumenau", uf, principal);

    public static CriarUsuarioRequest Usuario(
        string? email = "ana@exemplo.com",
        DateOnly? nascimento = null,
        params CriarEnderecoRequest?[] enderecos) =>
        new(
            "Ana",
            "Silva",
            email,
            Genero.Feminino,
            nascimento ?? new DateOnly(1990, 5, 20),
            enderecos.Length == 0 ? new CriarEnderecoRequest?[] { Endereco() } : enderecos);
}
