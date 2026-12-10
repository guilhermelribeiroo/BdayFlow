using BdayFlow.Application.Enderecos;
using BdayFlow.Domain.Entities;

namespace BdayFlow.Application.Usuarios;

internal static class UsuarioMapeamento
{
    public static UsuarioResumo ParaResumo(this Usuario usuario) =>
        new(
            usuario.Id,
            usuario.Nome,
            usuario.Sobrenome,
            usuario.Email,
            usuario.Genero,
            usuario.DataNascimento);

    public static UsuarioResponse ParaResponse(this Usuario usuario) =>
        new(
            usuario.Id,
            usuario.Nome,
            usuario.Sobrenome,
            usuario.Email,
            usuario.Genero,
            usuario.DataNascimento,
            usuario.DataCadastro,
            usuario.DataAtualizacao,
            usuario.Enderecos
                .OrderBy(e => e.Id)
                .Select(ParaResponse)
                .ToList());

    public static EnderecoResponse ParaResponse(this Endereco endereco) =>
        new(
            endereco.Id,
            endereco.UsuarioId,
            endereco.Cep,
            endereco.Logradouro,
            endereco.Numero,
            endereco.Complemento,
            endereco.Bairro,
            endereco.Cidade,
            endereco.Uf,
            endereco.Principal);

    public static DadosEndereco ParaDados(this CriarEnderecoRequest request) =>
        new(
            request.Cep!,
            request.Logradouro!,
            request.Numero!,
            request.Complemento,
            request.Bairro!,
            request.Cidade!,
            request.Uf!,
            request.Principal);
}
