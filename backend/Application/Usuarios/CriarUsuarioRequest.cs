using BdayFlow.Application.Enderecos;
using BdayFlow.Domain.Enums;

namespace BdayFlow.Application.Usuarios;

/// <summary>Dados para cadastrar um usuário com seus endereços.</summary>
/// <param name="Nome">Obrigatório, até 100 caracteres.</param>
/// <param name="Sobrenome">Obrigatório, até 100 caracteres.</param>
/// <param name="Email">Obrigatório, válido e único (sem diferenciar maiúsculas de minúsculas).</param>
/// <param name="Genero">Masculino, Feminino, Outro ou PrefiroNaoInformar.</param>
/// <param name="DataNascimento">Formato aaaa-mm-dd; não pode ser futura e exige idade mínima de 16 anos.</param>
/// <param name="Enderecos">Ao menos um endereço; com mais de um, exatamente um deve ser o principal.</param>
public sealed record CriarUsuarioRequest(
    string? Nome,
    string? Sobrenome,
    string? Email,
    Genero? Genero,
    DateOnly? DataNascimento,
    IReadOnlyList<CriarEnderecoRequest?>? Enderecos);
