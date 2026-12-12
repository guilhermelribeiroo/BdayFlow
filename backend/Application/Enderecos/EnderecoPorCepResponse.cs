namespace BdayFlow.Application.Enderecos;

/// <summary>Endereço encontrado a partir de um CEP.</summary>
public sealed record EnderecoPorCepResponse(
    string Cep,
    string Logradouro,
    string Bairro,
    string Cidade,
    string Uf);
