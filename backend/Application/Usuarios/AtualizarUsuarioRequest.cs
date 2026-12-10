using BdayFlow.Domain.Enums;

namespace BdayFlow.Application.Usuarios;

public sealed record AtualizarUsuarioRequest(
    string? Nome,
    string? Sobrenome,
    string? Email,
    Genero? Genero,
    DateOnly? DataNascimento);
