using BdayFlow.Application.Abstractions;
using BdayFlow.Application.Common;
using BdayFlow.Application.Enderecos;
using BdayFlow.Domain.Entities;
using BdayFlow.Domain.Exceptions;
using FluentValidation;

namespace BdayFlow.Application.Usuarios;

public sealed class UsuarioService
{
    private readonly IUsuarioRepository _usuarios;
    private readonly IUnitOfWork _unidadeDeTrabalho;
    private readonly IValidator<CriarUsuarioRequest> _validadorCriacao;
    private readonly IValidator<AtualizarUsuarioRequest> _validadorAtualizacao;
    private readonly IValidator<CriarEnderecoRequest> _validadorEndereco;
    private readonly IValidator<ListarUsuariosQuery> _validadorListagem;
    private readonly TimeProvider _relogio;

    public UsuarioService(
        IUsuarioRepository usuarios,
        IUnitOfWork unidadeDeTrabalho,
        IValidator<CriarUsuarioRequest> validadorCriacao,
        IValidator<AtualizarUsuarioRequest> validadorAtualizacao,
        IValidator<CriarEnderecoRequest> validadorEndereco,
        IValidator<ListarUsuariosQuery> validadorListagem,
        TimeProvider relogio)
    {
        _usuarios = usuarios;
        _unidadeDeTrabalho = unidadeDeTrabalho;
        _validadorCriacao = validadorCriacao;
        _validadorAtualizacao = validadorAtualizacao;
        _validadorEndereco = validadorEndereco;
        _validadorListagem = validadorListagem;
        _relogio = relogio;
    }

    public async Task<PagedResult<UsuarioResumo>> ListarAsync(
        ListarUsuariosQuery query,
        CancellationToken cancellationToken = default)
    {
        await _validadorListagem.ValidateAndThrowAsync(query, cancellationToken);
        return await _usuarios.ListarAsync(query, cancellationToken);
    }

    public async Task<UsuarioResponse> CriarAsync(
        CriarUsuarioRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await _validadorCriacao.ValidateAndThrowAsync(request, cancellationToken);

        var usuario = Usuario.Criar(
            request.Nome!,
            request.Sobrenome!,
            request.Email!,
            request.Genero!.Value,
            request.DataNascimento!.Value,
            request.Enderecos!.Select(e => e!.ParaDados()),
            _relogio);

        // Checagem prévia para o caso comum; a corrida entre duas requisições
        // simultâneas é barrada pelo índice único e traduzida pela unidade de trabalho.
        if (await _usuarios.EmailJaCadastradoAsync(usuario.Email, cancellationToken))
            throw ConflitoException.EmailJaCadastrado();

        await _usuarios.AdicionarAsync(usuario, cancellationToken);
        await _unidadeDeTrabalho.SalvarAsync(cancellationToken);

        return usuario.ParaResponse();
    }

    public async Task<UsuarioResponse> ObterPorIdAsync(
        long id,
        CancellationToken cancellationToken = default)
    {
        var usuario = await _usuarios.ObterPorIdAsync(id, cancellationToken)
            ?? throw new NaoEncontradoException("Usuário não encontrado.");

        return usuario.ParaResponse();
    }

    public async Task<UsuarioResponse> AtualizarAsync(
        long id,
        AtualizarUsuarioRequest request,
        CancellationToken cancellationToken = default)
    {
        await _validadorAtualizacao.ValidateAndThrowAsync(request, cancellationToken);

        var usuario = await _usuarios.ObterParaAtualizacaoAsync(id, cancellationToken)
            ?? throw new NaoEncontradoException("Usuário não encontrado.");

        var emailNormalizado = request.Email!.Trim().ToLowerInvariant();
        if (await _usuarios.EmailJaCadastradoPorOutroUsuarioAsync(
                emailNormalizado, id, cancellationToken))
        {
            throw ConflitoException.EmailJaCadastrado();
        }

        usuario.Atualizar(
            request.Nome!,
            request.Sobrenome!,
            request.Email!,
            request.Genero!.Value,
            request.DataNascimento!.Value,
            _relogio);

        await _unidadeDeTrabalho.SalvarAsync(cancellationToken);
        return usuario.ParaResponse();
    }

    public async Task RemoverAsync(long id, CancellationToken cancellationToken = default)
    {
        var usuario = await _usuarios.ObterParaAtualizacaoAsync(id, cancellationToken)
            ?? throw new NaoEncontradoException("Usuário não encontrado.");

        await _usuarios.RemoverAsync(usuario, cancellationToken);
        await _unidadeDeTrabalho.SalvarAsync(cancellationToken);
    }

    public async Task<EnderecoResponse> AdicionarEnderecoAsync(
        long usuarioId,
        CriarEnderecoRequest request,
        CancellationToken cancellationToken = default)
    {
        await _validadorEndereco.ValidateAndThrowAsync(request, cancellationToken);

        var usuario = await _usuarios.ObterParaAtualizacaoAsync(usuarioId, cancellationToken)
            ?? throw new NaoEncontradoException("Usuário não encontrado.");

        var endereco = usuario.AdicionarEndereco(request.ParaDados());
        await _unidadeDeTrabalho.SalvarAsync(cancellationToken);
        return endereco.ParaResponse();
    }

    public async Task<EnderecoResponse> AtualizarEnderecoAsync(
        long usuarioId,
        long enderecoId,
        CriarEnderecoRequest request,
        CancellationToken cancellationToken = default)
    {
        await _validadorEndereco.ValidateAndThrowAsync(request, cancellationToken);

        var usuario = await _usuarios.ObterParaAtualizacaoAsync(usuarioId, cancellationToken)
            ?? throw new NaoEncontradoException("Usuário não encontrado.");

        usuario.AtualizarEndereco(enderecoId, request.ParaDados());
        await _unidadeDeTrabalho.SalvarAsync(cancellationToken);

        var endereco = usuario.Enderecos.Single(e => e.Id == enderecoId);
        return endereco.ParaResponse();
    }

    public async Task RemoverEnderecoAsync(
        long usuarioId,
        long enderecoId,
        CancellationToken cancellationToken = default)
    {
        var usuario = await _usuarios.ObterParaAtualizacaoAsync(usuarioId, cancellationToken)
            ?? throw new NaoEncontradoException("Usuário não encontrado.");

        usuario.RemoverEndereco(enderecoId);
        await _unidadeDeTrabalho.SalvarAsync(cancellationToken);
    }
}
