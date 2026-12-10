using BdayFlow.Application.Enderecos;
using BdayFlow.Domain.Enums;

namespace BdayFlow.Application.Usuarios;

public sealed record UsuarioResponse(
    long Id,
    string Nome,
    string Sobrenome,
    string Email,
    Genero Genero,
    DateOnly DataNascimento,
    DateTime DataCadastro,
    DateTime DataAtualizacao,
    IReadOnlyList<EnderecoResponse> Enderecos);
