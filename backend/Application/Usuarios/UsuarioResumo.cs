using BdayFlow.Domain.Enums;

namespace BdayFlow.Application.Usuarios;

public sealed record UsuarioResumo(
    long Id,
    string Nome,
    string Sobrenome,
    string Email,
    Genero Genero,
    DateOnly DataNascimento);
