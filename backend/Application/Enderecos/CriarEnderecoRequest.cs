namespace BdayFlow.Application.Enderecos;

/// <summary>Endereço informado no cadastro do usuário.</summary>
/// <param name="Cep">8 dígitos, sem máscara (ex.: 89010000).</param>
/// <param name="Logradouro">Obrigatório, até 150 caracteres.</param>
/// <param name="Numero">Obrigatório, somente dígitos.</param>
/// <param name="Complemento">Opcional, até 100 caracteres.</param>
/// <param name="Bairro">Obrigatório, até 100 caracteres.</param>
/// <param name="Cidade">Obrigatória, até 100 caracteres.</param>
/// <param name="Uf">Sigla de uma das 27 unidades federativas (ex.: SC).</param>
/// <param name="Principal">Marca o endereço principal. Com um único endereço, ele já é o principal.</param>
public sealed record CriarEnderecoRequest(
    string? Cep,
    string? Logradouro,
    string? Numero,
    string? Complemento,
    string? Bairro,
    string? Cidade,
    string? Uf,
    bool Principal);
