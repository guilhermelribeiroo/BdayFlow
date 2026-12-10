using BdayFlow.Application.Tests.Support;
using BdayFlow.Application.Enderecos;
using BdayFlow.Application.Usuarios;
using BdayFlow.Domain.Enums;
using BdayFlow.Domain.Exceptions;
using FluentValidation;
using Xunit;

namespace BdayFlow.Application.Tests;

public class UsuarioServiceTests
{
    private readonly RepositorioEmMemoria _repositorio = new();
    private readonly UsuarioService _service;

    public UsuarioServiceTests()
    {
        var relogio = RelogioFalso.EmDataLocal(2026, 12, 7);
        _service = new UsuarioService(
            _repositorio,
            _repositorio,
            new CriarUsuarioValidator(relogio),
            new AtualizarUsuarioValidator(relogio),
            new CriarEnderecoValidator(),
            new ListarUsuariosQueryValidator(),
            relogio);
    }

    [Fact]
    public async Task Criar_salva_o_usuario_e_devolve_os_dados_com_ids()
    {
        var resposta = await _service.CriarAsync(Requests.Usuario());

        Assert.True(resposta.Id > 0);
        Assert.Equal("Ana", resposta.Nome);
        Assert.Equal(Genero.Feminino, resposta.Genero);
        Assert.Equal(new DateOnly(1990, 5, 20), resposta.DataNascimento);
        Assert.Equal(resposta.DataCadastro, resposta.DataAtualizacao);

        var endereco = Assert.Single(resposta.Enderecos);
        Assert.True(endereco.Id > 0);
        Assert.True(endereco.Principal);
        Assert.Equal("89010000", endereco.Cep);

        Assert.Equal(1, _repositorio.Salvamentos);
        Assert.Single(_repositorio.Salvos);
    }

    [Fact]
    public async Task Criar_normaliza_o_email_e_o_endereco_unico_vira_principal()
    {
        var resposta = await _service.CriarAsync(Requests.Usuario(
            email: "  Ana.Silva@Exemplo.COM ",
            enderecos: Requests.Endereco(principal: false)));

        Assert.Equal("ana.silva@exemplo.com", resposta.Email);
        Assert.True(Assert.Single(resposta.Enderecos).Principal);
    }

    [Fact]
    public async Task Criar_com_varios_enderecos_preserva_qual_e_o_principal()
    {
        var resposta = await _service.CriarAsync(Requests.Usuario(enderecos: new[]
        {
            Requests.Endereco(false),
            Requests.Endereco(true, numero: "200")
        }));

        Assert.Equal(2, resposta.Enderecos.Count);
        Assert.Equal("200", Assert.Single(resposta.Enderecos, e => e.Principal).Numero);
    }

    [Theory]
    [InlineData("ana@exemplo.com")]
    [InlineData("ANA@exemplo.com")]
    [InlineData("  Ana@Exemplo.Com ")]
    public async Task Email_ja_cadastrado_gera_conflito_sem_diferenciar_maiusculas(string segundoEmail)
    {
        await _service.CriarAsync(Requests.Usuario(email: "ana@exemplo.com"));

        var excecao = await Assert.ThrowsAsync<ConflitoException>(
            () => _service.CriarAsync(Requests.Usuario(email: segundoEmail)));

        Assert.Contains("e-mail", excecao.Message);
        Assert.Single(_repositorio.Salvos);
        Assert.Equal(1, _repositorio.Salvamentos);
    }

    [Fact]
    public async Task Dados_invalidos_geram_erro_de_validacao_e_nada_e_salvo()
    {
        var excecao = await Assert.ThrowsAsync<ValidationException>(
            () => _service.CriarAsync(Requests.Usuario(email: "invalido")));

        Assert.Contains(excecao.Errors, e => e.PropertyName == "Email");
        Assert.Equal(0, _repositorio.Salvamentos);
        Assert.Empty(_repositorio.Salvos);
    }

    [Fact]
    public async Task Obter_devolve_o_usuario_cadastrado_com_seus_enderecos()
    {
        var criado = await _service.CriarAsync(Requests.Usuario(enderecos: new[]
        {
            Requests.Endereco(true),
            Requests.Endereco(false, numero: "200")
        }));

        var obtido = await _service.ObterPorIdAsync(criado.Id);

        Assert.Equal(criado.Id, obtido.Id);
        Assert.Equal("ana@exemplo.com", obtido.Email);
        Assert.Equal(2, obtido.Enderecos.Count);
    }

    [Fact]
    public async Task Obter_usuario_inexistente_lanca_nao_encontrado()
    {
        await Assert.ThrowsAsync<NaoEncontradoException>(() => _service.ObterPorIdAsync(999));
    }

    [Fact]
    public async Task Atualizar_preserva_enderecos_e_aceita_o_proprio_email()
    {
        var criado = await _service.CriarAsync(Requests.Usuario());

        var atualizado = await _service.AtualizarAsync(criado.Id, new AtualizarUsuarioRequest(
            "Maria", "Souza", "ANA@EXEMPLO.COM", Genero.Outro, new DateOnly(1985, 1, 2)));

        Assert.Equal("Maria", atualizado.Nome);
        Assert.Equal("ana@exemplo.com", atualizado.Email);
        Assert.Equal(Genero.Outro, atualizado.Genero);
        Assert.Equal(criado.Enderecos, atualizado.Enderecos);
        Assert.True(atualizado.DataAtualizacao >= criado.DataAtualizacao);
    }

    [Fact]
    public async Task Listar_filtra_e_pagina_resultados()
    {
        await _service.CriarAsync(Requests.Usuario(email: "ana.primeira@exemplo.com"));
        await _service.CriarAsync(Requests.Usuario(email: "ana.segunda@exemplo.com"));

        var pagina = await _service.ListarAsync(new ListarUsuariosQuery(
            Email: "ANA.", Pagina: 2, TamanhoPagina: 1));

        Assert.Equal(2, pagina.Total);
        Assert.Equal(2, pagina.Pagina);
        Assert.Single(pagina.Items);
        Assert.Equal("ana.segunda@exemplo.com", pagina.Items[0].Email);
    }

    [Fact]
    public async Task Atualizar_com_email_de_outro_usuario_gera_conflito_sem_alterar_o_usuario()
    {
        var primeiro = await _service.CriarAsync(
            Requests.Usuario(email: "ana.primeira@exemplo.com"));
        await _service.CriarAsync(Requests.Usuario(email: "ana.segunda@exemplo.com"));

        await Assert.ThrowsAsync<ConflitoException>(() => _service.AtualizarAsync(
            primeiro.Id,
            new AtualizarUsuarioRequest(
                "Maria", "Souza", "ANA.SEGUNDA@EXEMPLO.COM", Genero.Outro, new DateOnly(1985, 1, 2))));

        var consulta = await _service.ObterPorIdAsync(primeiro.Id);
        Assert.Equal("Ana", consulta.Nome);
        Assert.Equal("ana.primeira@exemplo.com", consulta.Email);
    }

    [Fact]
    public async Task Listar_rejeita_pagina_acima_do_limite()
    {
        var excecao = await Assert.ThrowsAsync<ValidationException>(
            () => _service.ListarAsync(new ListarUsuariosQuery(Pagina: int.MaxValue)));

        Assert.Contains(excecao.Errors, e => e.PropertyName == "Pagina");
    }
}
