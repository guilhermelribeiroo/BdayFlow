namespace BdayFlow.Application.Enderecos;

public sealed record EnderecoResponse(
    long Id,
    long UsuarioId,
    string Cep,
    string Logradouro,
    string Numero,
    string? Complemento,
    string Bairro,
    string Cidade,
    string Uf,
    bool Principal);
