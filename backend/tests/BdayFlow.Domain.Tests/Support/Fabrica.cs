using System.Reflection;
using BdayFlow.Domain.Entities;
using BdayFlow.Domain.Enums;

namespace BdayFlow.Domain.Tests.Support;

internal static class Fabrica
{
    /// <summary>Data local usada como "hoje" na maioria dos testes: 07/12/2026.</summary>
    public static RelogioFalso Hoje() => RelogioFalso.EmDataLocal(2026, 12, 7);

    public static DadosEndereco Endereco(
        bool principal = false,
        string cep = "89010000",
        string numero = "100",
        string uf = "SC") =>
        new(cep, "Rua XV de Novembro", numero, "Sala 2", "Centro", "Blumenau", uf, principal);

    public static Usuario Usuario(
        TimeProvider? relogio = null,
        string email = "ana@exemplo.com",
        DateOnly? nascimento = null,
        IEnumerable<DadosEndereco>? enderecos = null) =>
        Domain.Entities.Usuario.Criar(
            "Ana",
            "Silva",
            email,
            Genero.Feminino,
            nascimento ?? new DateOnly(1990, 5, 20),
            enderecos ?? new[] { Endereco(principal: true) },
            relogio ?? Hoje());

    /// <summary>
    /// Simula a persistência atribuindo Ids sequenciais (1, 2, 3...) aos endereços,
    /// já que o Id é gerado pelo banco e não tem setter público.
    /// </summary>
    public static Usuario ComIds(this Usuario usuario)
    {
        var propriedade = typeof(BaseEntity).GetProperty(
            nameof(BaseEntity.Id), BindingFlags.Instance | BindingFlags.Public)!;

        long proximo = 1;
        foreach (var endereco in usuario.Enderecos)
            propriedade.SetValue(endereco, proximo++);

        return usuario;
    }

    public static Usuario ComEnderecos(params DadosEndereco[] enderecos) =>
        Usuario(enderecos: enderecos).ComIds();

    public static Endereco Principal(this Usuario usuario) =>
        usuario.Enderecos.Single(e => e.Principal);
}
