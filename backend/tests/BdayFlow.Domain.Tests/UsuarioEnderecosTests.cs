using BdayFlow.Domain.Exceptions;
using BdayFlow.Domain.Tests.Support;
using Xunit;

namespace BdayFlow.Domain.Tests;

public class UsuarioEnderecosTests
{
    // ---------- adicionar ----------

    [Fact]
    public void Adicionar_endereco_nao_principal_mantem_o_principal_atual()
    {
        var usuario = Fabrica.ComEnderecos(Fabrica.Endereco(principal: true));

        usuario.AdicionarEndereco(Fabrica.Endereco(numero: "200"));

        Assert.Equal(2, usuario.Enderecos.Count);
        Assert.Equal("100", usuario.Principal().Numero);
    }

    [Fact]
    public void Adicionar_endereco_principal_desmarca_o_anterior()
    {
        var usuario = Fabrica.ComEnderecos(Fabrica.Endereco(principal: true));

        var novo = usuario.AdicionarEndereco(Fabrica.Endereco(principal: true, numero: "200"));

        Assert.Equal(2, usuario.Enderecos.Count);
        Assert.Equal(1, usuario.Enderecos.Count(e => e.Principal));
        Assert.True(novo.Principal);
        Assert.Equal("200", usuario.Principal().Numero);
    }

    [Fact]
    public void Adicionar_endereco_invalido_nao_altera_o_usuario()
    {
        var usuario = Fabrica.ComEnderecos(Fabrica.Endereco(principal: true));

        Assert.Throws<DomainException>(
            () => usuario.AdicionarEndereco(Fabrica.Endereco(principal: true, cep: "123")));

        Assert.Single(usuario.Enderecos);
        Assert.Equal("100", usuario.Principal().Numero);
    }

    // ---------- definir principal ----------

    [Fact]
    public void Definir_principal_troca_o_principal_e_mantem_apenas_um()
    {
        var usuario = Fabrica.ComEnderecos(
            Fabrica.Endereco(principal: true),
            Fabrica.Endereco(numero: "200"),
            Fabrica.Endereco(numero: "300"));

        usuario.DefinirPrincipal(3);

        Assert.Equal(1, usuario.Enderecos.Count(e => e.Principal));
        Assert.Equal("300", usuario.Principal().Numero);
    }

    [Fact]
    public void Definir_principal_de_endereco_inexistente_lanca_nao_encontrado()
    {
        var usuario = Fabrica.ComEnderecos(Fabrica.Endereco(principal: true));

        Assert.Throws<NaoEncontradoException>(() => usuario.DefinirPrincipal(99));
        Assert.Equal("100", usuario.Principal().Numero);
    }

    // ---------- atualizar endereço ----------

    [Fact]
    public void Atualizar_endereco_altera_os_dados()
    {
        var usuario = Fabrica.ComEnderecos(Fabrica.Endereco(principal: true));

        usuario.AtualizarEndereco(1, Fabrica.Endereco(principal: true, cep: "01001000", numero: "55", uf: "SP"));

        var endereco = usuario.Enderecos.Single();
        Assert.Equal("01001000", endereco.Cep);
        Assert.Equal("55", endereco.Numero);
        Assert.Equal("SP", endereco.Uf);
        Assert.True(endereco.Principal);
    }

    [Fact]
    public void Atualizar_endereco_marcando_como_principal_desmarca_o_anterior()
    {
        var usuario = Fabrica.ComEnderecos(
            Fabrica.Endereco(principal: true),
            Fabrica.Endereco(numero: "200"));

        usuario.AtualizarEndereco(2, Fabrica.Endereco(principal: true, numero: "200"));

        Assert.Equal(1, usuario.Enderecos.Count(e => e.Principal));
        Assert.Equal("200", usuario.Principal().Numero);
    }

    [Fact]
    public void Atualizar_o_endereco_principal_desmarcando_o_principal_e_rejeitado()
    {
        var usuario = Fabrica.ComEnderecos(
            Fabrica.Endereco(principal: true),
            Fabrica.Endereco(numero: "200"));

        Assert.Throws<DomainException>(
            () => usuario.AtualizarEndereco(1, Fabrica.Endereco(principal: false)));

        Assert.Equal("100", usuario.Principal().Numero);
    }

    [Fact]
    public void Atualizar_endereco_com_dado_invalido_nao_altera_nada()
    {
        var usuario = Fabrica.ComEnderecos(Fabrica.Endereco(principal: true));

        Assert.Throws<DomainException>(
            () => usuario.AtualizarEndereco(1, Fabrica.Endereco(principal: true, numero: "10", uf: "XX")));

        var endereco = usuario.Enderecos.Single();
        Assert.Equal("100", endereco.Numero);
        Assert.Equal("SC", endereco.Uf);
    }

    [Fact]
    public void Atualizar_endereco_inexistente_lanca_nao_encontrado()
    {
        var usuario = Fabrica.ComEnderecos(Fabrica.Endereco(principal: true));

        Assert.Throws<NaoEncontradoException>(
            () => usuario.AtualizarEndereco(99, Fabrica.Endereco(principal: true)));
    }

    // ---------- remover ----------

    [Fact]
    public void Remover_o_unico_endereco_e_rejeitado()
    {
        var usuario = Fabrica.ComEnderecos(Fabrica.Endereco(principal: true));

        var excecao = Assert.Throws<DomainException>(() => usuario.RemoverEndereco(1));

        Assert.Contains("único endereço", excecao.Message);
        Assert.Single(usuario.Enderecos);
    }

    [Fact]
    public void Remover_o_principal_havendo_outros_enderecos_e_rejeitado()
    {
        var usuario = Fabrica.ComEnderecos(
            Fabrica.Endereco(principal: true),
            Fabrica.Endereco(numero: "200"));

        var excecao = Assert.Throws<DomainException>(() => usuario.RemoverEndereco(1));

        Assert.Contains("outro endereço como principal", excecao.Message);
        Assert.Equal(2, usuario.Enderecos.Count);
    }

    [Fact]
    public void Remover_endereco_nao_principal_funciona_e_o_principal_continua()
    {
        var usuario = Fabrica.ComEnderecos(
            Fabrica.Endereco(principal: true),
            Fabrica.Endereco(numero: "200"));

        usuario.RemoverEndereco(2);

        Assert.Single(usuario.Enderecos);
        Assert.Equal("100", usuario.Principal().Numero);
    }

    [Fact]
    public void Remover_depois_de_trocar_o_principal_funciona()
    {
        var usuario = Fabrica.ComEnderecos(
            Fabrica.Endereco(principal: true),
            Fabrica.Endereco(numero: "200"));

        usuario.DefinirPrincipal(2);
        usuario.RemoverEndereco(1);

        Assert.Single(usuario.Enderecos);
        Assert.Equal("200", usuario.Principal().Numero);
    }

    [Fact]
    public void Remover_endereco_inexistente_lanca_nao_encontrado()
    {
        var usuario = Fabrica.ComEnderecos(
            Fabrica.Endereco(principal: true),
            Fabrica.Endereco(numero: "200"));

        Assert.Throws<NaoEncontradoException>(() => usuario.RemoverEndereco(99));
        Assert.Equal(2, usuario.Enderecos.Count);
    }
}
