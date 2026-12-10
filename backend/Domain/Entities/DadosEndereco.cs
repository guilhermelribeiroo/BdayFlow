namespace BdayFlow.Domain.Entities;

/// <summary>
/// Dados de entrada para criar ou atualizar um endereço.
/// O CEP é recebido e gravado sem máscara (8 dígitos).
/// </summary>
public sealed record DadosEndereco(
    string Cep,
    string Logradouro,
    string Numero,
    string? Complemento,
    string Bairro,
    string Cidade,
    string Uf,
    bool Principal);
