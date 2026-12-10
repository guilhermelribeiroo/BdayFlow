using BdayFlow.Domain.Entities;
using BdayFlow.Domain.Enums;
using BdayFlow.Domain.Exceptions;
using BdayFlow.Domain.Tests.Support;
using Xunit;

namespace BdayFlow.Domain.Tests;

public class UsuarioCriarTests
{
    // Hoje (relógio fixo) = 07/12/2026

    [Fact]
    public void Criar_com_dados_validos_preenche_os_campos_e_a_data_de_cadastro()
    {
        var relogio = Fabrica.Hoje();

        var usuario = Fabrica.Usuario(relogio);

        Assert.Equal("Ana", usuario.Nome);
        Assert.Equal("Silva", usuario.Sobrenome);
        Assert.Equal(Genero.Feminino, usuario.Genero);
        Assert.Equal(relogio.GetUtcNow().UtcDateTime, usuario.DataCadastro);
        Assert.Equal(DateTimeKind.Utc, usuario.DataCadastro.Kind);
        Assert.Equal(usuario.DataCadastro, usuario.DataAtualizacao);
    }

    // ---------- data de nascimento ----------

    [Theory]
    [InlineData("2010-12-07")] // completa exatamente 16 anos hoje
    [InlineData("2010-12-06")] // 16 anos e 1 dia
    [InlineData("1950-01-01")]
    public void Data_de_nascimento_com_16_anos_ou_mais_e_aceita(string nascimento)
    {
        var usuario = Fabrica.Usuario(nascimento: DateOnly.Parse(nascimento));

        Assert.Equal(DateOnly.Parse(nascimento), usuario.DataNascimento);
    }

    [Theory]
    [InlineData("2010-12-08")] // 15 anos e 364 dias
    [InlineData("2020-01-01")]
    public void Data_de_nascimento_com_menos_de_16_anos_e_rejeitada(string nascimento)
    {
        var excecao = Assert.Throws<DomainException>(
            () => Fabrica.Usuario(nascimento: DateOnly.Parse(nascimento)));

        Assert.Contains("16 anos", excecao.Message);
    }

    [Fact]
    public void Data_de_nascimento_futura_e_rejeitada()
    {
        var excecao = Assert.Throws<DomainException>(
            () => Fabrica.Usuario(nascimento: new DateOnly(2026, 12, 8)));

        Assert.Contains("futura", excecao.Message);
    }

    [Fact]
    public void A_idade_usa_a_data_local_e_nao_a_data_utc()
    {
        // 08/12/2026 01:00 UTC = 07/12/2026 22:00 em Brasília: ainda é dia 07 no Brasil.
        var relogio = new RelogioFalso(new DateTimeOffset(2026, 12, 8, 1, 0, 0, TimeSpan.Zero));

        // Faria 16 anos em 08/12/2026: no Brasil ainda tem 15, apesar de ser dia 08 em UTC.
        Assert.Throws<DomainException>(
            () => Fabrica.Usuario(relogio, nascimento: new DateOnly(2010, 12, 8)));
    }

    [Fact]
    public void Quem_nasceu_em_29_de_fevereiro_e_aceito_no_cadastro()
    {
        var usuario = Fabrica.Usuario(nascimento: new DateOnly(2000, 2, 29));

        Assert.Equal(new DateOnly(2000, 2, 29), usuario.DataNascimento);
    }

    [Theory]
    [InlineData("2008-02-29", "2024-02-28", 15)] // 2024 é bissexto: ainda não fez 16
    [InlineData("2008-02-29", "2024-02-29", 16)]
    [InlineData("2000-02-29", "2025-02-27", 24)] // 2025 não é bissexto
    [InlineData("2000-02-29", "2025-02-28", 25)] // completa anos em 28/02
    [InlineData("2000-02-29", "2025-03-01", 25)]
    [InlineData("1990-05-20", "2026-05-19", 35)]
    [InlineData("1990-05-20", "2026-05-20", 36)]
    public void CalcularIdade_considera_dia_e_mes_e_o_29_de_fevereiro(
        string nascimento, string hoje, int esperada)
    {
        var idade = Usuario.CalcularIdade(DateOnly.Parse(nascimento), DateOnly.Parse(hoje));

        Assert.Equal(esperada, idade);
    }

    // ---------- e-mail ----------

    [Fact]
    public void Email_e_normalizado_sem_espacos_e_em_minusculas()
    {
        var usuario = Fabrica.Usuario(email: "  Ana.Silva@Exemplo.COM ");

        Assert.Equal("ana.silva@exemplo.com", usuario.Email);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("sem-arroba")]
    [InlineData("@exemplo.com")]
    [InlineData("ana@")]
    [InlineData("Ana Silva <ana@exemplo.com>")]
    public void Email_invalido_e_rejeitado(string email)
    {
        Assert.Throws<DomainException>(() => Fabrica.Usuario(email: email));
    }

    [Theory]
    [InlineData("ana@exemplo.com", true)]
    [InlineData("  Ana.Silva@Exemplo.COM ", true)]
    [InlineData("ana+filtro@exemplo.com.br", true)]
    [InlineData("sem-arroba", false)]
    [InlineData("ana@", false)]
    [InlineData("@exemplo.com", false)]
    [InlineData("Ana <ana@exemplo.com>", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void EmailEhValido_e_a_regra_unica_de_aceite(string? email, bool esperado)
    {
        Assert.Equal(esperado, Usuario.EmailEhValido(email));
    }

    [Fact]
    public void EmailEhValido_rejeita_mais_de_254_caracteres()
    {
        Assert.False(Usuario.EmailEhValido(new string('a', 250) + "@x.com"));
    }

    // ---------- nome, sobrenome e gênero ----------

    [Fact]
    public void Nome_e_sobrenome_sao_obrigatorios_e_limitados_a_100_caracteres()
    {
        var enderecos = new[] { Fabrica.Endereco(principal: true) };
        var nascimento = new DateOnly(1990, 5, 20);
        var relogio = Fabrica.Hoje();

        Assert.Throws<DomainException>(() => Usuario.Criar(
            " ", "Silva", "a@b.com", Genero.Outro, nascimento, enderecos, relogio));
        Assert.Throws<DomainException>(() => Usuario.Criar(
            "Ana", "", "a@b.com", Genero.Outro, nascimento, enderecos, relogio));
        Assert.Throws<DomainException>(() => Usuario.Criar(
            new string('a', 101), "Silva", "a@b.com", Genero.Outro, nascimento, enderecos, relogio));
        Assert.Throws<DomainException>(() => Usuario.Criar(
            "Ana", new string('a', 101), "a@b.com", Genero.Outro, nascimento, enderecos, relogio));

        var limite = Usuario.Criar(
            new string('a', 100), new string('b', 100), "a@b.com", Genero.Outro, nascimento, enderecos, relogio);
        Assert.Equal(100, limite.Nome.Length);
    }

    [Fact]
    public void Genero_tem_exatamente_os_valores_do_pdf() =>
        Assert.Equal(
            new[] { "Feminino", "Masculino", "Outro", "PrefiroNaoInformar" },
            Enum.GetNames<Genero>().OrderBy(n => n));

    [Theory]
    [InlineData(Genero.Masculino)]
    [InlineData(Genero.Feminino)]
    [InlineData(Genero.Outro)]
    [InlineData(Genero.PrefiroNaoInformar)]
    public void Todos_os_generos_do_enum_sao_aceitos(Genero genero)
    {
        var usuario = Usuario.Criar(
            "Ana", "Silva", "a@b.com", genero, new DateOnly(1990, 5, 20),
            new[] { Fabrica.Endereco() }, Fabrica.Hoje());

        Assert.Equal(genero, usuario.Genero);
    }

    [Fact]
    public void Genero_fora_do_enum_e_rejeitado()
    {
        Assert.Throws<DomainException>(() => Usuario.Criar(
            "Ana", "Silva", "a@b.com", (Genero)99, new DateOnly(1990, 5, 20),
            new[] { Fabrica.Endereco() }, Fabrica.Hoje()));
    }

    // ---------- endereços no cadastro ----------

    [Fact]
    public void Usuario_sem_endereco_e_rejeitado()
    {
        var excecao = Assert.Throws<DomainException>(
            () => Fabrica.Usuario(enderecos: Array.Empty<DadosEndereco>()));

        Assert.Contains("ao menos um endereço", excecao.Message);
    }

    [Fact]
    public void Endereco_unico_vira_o_principal_mesmo_sem_a_marcacao()
    {
        var usuario = Fabrica.Usuario(enderecos: new[] { Fabrica.Endereco(principal: false) });

        Assert.True(usuario.Principal().Principal);
        Assert.Single(usuario.Enderecos);
    }

    [Fact]
    public void Varios_enderecos_exigem_exatamente_um_principal()
    {
        Assert.Throws<DomainException>(() => Fabrica.Usuario(enderecos: new[]
        {
            Fabrica.Endereco(), Fabrica.Endereco(numero: "200")
        }));

        Assert.Throws<DomainException>(() => Fabrica.Usuario(enderecos: new[]
        {
            Fabrica.Endereco(principal: true), Fabrica.Endereco(principal: true, numero: "200")
        }));

        var usuario = Fabrica.Usuario(enderecos: new[]
        {
            Fabrica.Endereco(), Fabrica.Endereco(principal: true, numero: "200")
        });

        Assert.Equal(2, usuario.Enderecos.Count);
        Assert.Equal("200", usuario.Principal().Numero);
    }

    // ---------- atualizar dados pessoais ----------

    [Fact]
    public void Atualizar_altera_dados_pessoais_e_preenche_a_data_de_atualizacao()
    {
        var usuario = Fabrica.Usuario();
        var enderecosAntes = usuario.Enderecos.ToList();
        var relogio = RelogioFalso.EmDataLocal(2026, 12, 20);

        usuario.Atualizar(
            "Maria", "Souza", "MARIA@Exemplo.com", Genero.Outro, new DateOnly(1985, 1, 2), relogio);

        Assert.Equal("Maria", usuario.Nome);
        Assert.Equal("maria@exemplo.com", usuario.Email);
        Assert.Equal(Genero.Outro, usuario.Genero);
        Assert.Equal(new DateOnly(1985, 1, 2), usuario.DataNascimento);
        Assert.Equal(relogio.GetUtcNow().UtcDateTime, usuario.DataAtualizacao);
        Assert.True(enderecosAntes.SequenceEqual(usuario.Enderecos));
    }

    [Fact]
    public void Atualizar_com_dado_invalido_nao_altera_nada()
    {
        var usuario = Fabrica.Usuario();

        Assert.Throws<DomainException>(() => usuario.Atualizar(
            "Maria", "Souza", "email-invalido", Genero.Outro, new DateOnly(1985, 1, 2), Fabrica.Hoje()));

        Assert.Equal("Ana", usuario.Nome);
        Assert.Equal("ana@exemplo.com", usuario.Email);
        Assert.Equal(usuario.DataCadastro, usuario.DataAtualizacao);
    }

    [Fact]
    public void Nascido_em_29_02_em_ano_nao_bissexto_completa_idade_no_dia_28()
    {
        // nascido em 29/02/2000, referência 28/02/2025 → idade 25
        var nascimento = new DateOnly(2000, 2, 29);
        var referencia = new DateOnly(2025, 2, 28);

        var idade = Usuario.CalcularIdade(nascimento, referencia);

        Assert.Equal(25, idade);
    }

    [Fact]
    public void Nascido_em_29_02_em_ano_bissexto_nao_recua_um_dia()
    {
        // nascido em 29/02/2000, referência 29/02/2024 (bissexto) → idade 24
        var nascimento = new DateOnly(2000, 2, 29);
        var referencia = new DateOnly(2024, 2, 29);

        var idade = Usuario.CalcularIdade(nascimento, referencia);

        Assert.Equal(24, idade);
    }
}
