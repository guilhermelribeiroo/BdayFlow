using BdayFlow.Application.Enderecos;
using BdayFlow.Application.Tests.Support;
using BdayFlow.Application.Usuarios;
using BdayFlow.Domain.Enums;
using Xunit;

namespace BdayFlow.Application.Tests;

public class CriarUsuarioValidatorTests
{
    // Hoje (relógio fixo) = 07/12/2026
    private static readonly CriarUsuarioValidator Validador =
        new(RelogioFalso.EmDataLocal(2026, 12, 7));

    private static async Task<Dictionary<string, string[]>> ErrosAsync(CriarUsuarioRequest request)
    {
        var resultado = await Validador.ValidateAsync(request);

        return resultado.Errors
            .GroupBy(e => e.PropertyName)
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
    }

    [Fact]
    public async Task Cadastro_valido_nao_tem_erros()
    {
        Assert.Equal(0, (await ErrosAsync(Requests.Usuario())).Count);
    }

    [Fact]
    public async Task Cadastro_totalmente_vazio_reporta_todos_os_campos_de_uma_vez()
    {
        var erros = await ErrosAsync(new CriarUsuarioRequest(null, null, null, null, null, null));

        Assert.Equal(
            new[] { "Nome", "Sobrenome", "Email", "Genero", "DataNascimento", "Enderecos" }.OrderBy(x => x),
            erros.Keys.OrderBy(x => x));
        Assert.Equal("O nome é obrigatório.", erros["Nome"][0]);
        Assert.Equal("Informe ao menos um endereço.", erros["Enderecos"][0]);
    }

    // ---------- nome ----------

    [Fact]
    public async Task Nome_e_sobrenome_respeitam_o_limite_de_100_caracteres()
    {
        var noLimite = Requests.Usuario() with { Nome = new string('a', 100), Sobrenome = new string('b', 100) };
        Assert.Equal(0, (await ErrosAsync(noLimite)).Count);

        var acima = Requests.Usuario() with { Nome = new string('a', 101), Sobrenome = new string('b', 101) };
        var erros = await ErrosAsync(acima);

        Assert.Equal("O nome deve ter no máximo 100 caracteres.", erros["Nome"][0]);
        Assert.Equal("O sobrenome deve ter no máximo 100 caracteres.", erros["Sobrenome"][0]);
    }

    // ---------- e-mail ----------

    [Theory]
    [InlineData("sem-arroba")]
    [InlineData("@exemplo.com")]
    [InlineData("ana@")]
    [InlineData("Ana Silva <ana@exemplo.com>")]
    public async Task Email_invalido_e_rejeitado(string email)
    {
        var erros = await ErrosAsync(Requests.Usuario(email: email));

        Assert.Equal("Informe um e-mail válido.", erros["Email"][0]);
    }

    [Fact]
    public async Task Email_com_mais_de_254_caracteres_e_rejeitado()
    {
        var longo = new string('a', 250) + "@x.com";

        var erros = await ErrosAsync(Requests.Usuario(email: longo));

        Assert.Equal("O e-mail deve ter no máximo 254 caracteres.", erros["Email"][0]);
    }

    [Fact]
    public async Task Email_com_maiusculas_e_espacos_nas_pontas_e_aceito()
    {
        Assert.Equal(0, (await ErrosAsync(Requests.Usuario(email: "  Ana@Exemplo.COM "))).Count);
    }

    // ---------- gênero ----------

    [Fact]
    public async Task Genero_e_obrigatorio_e_deve_existir_no_enum()
    {
        var ausente = await ErrosAsync(Requests.Usuario() with { Genero = null });
        Assert.Equal("O gênero é obrigatório.", ausente["Genero"][0]);

        var invalido = await ErrosAsync(Requests.Usuario() with { Genero = (Genero)99 });
        Assert.Equal("O gênero informado é inválido.", invalido["Genero"][0]);
    }

    // ---------- data de nascimento ----------

    [Theory]
    [InlineData("2010-12-07")] // 16 anos exatos hoje
    [InlineData("2000-02-29")]
    public async Task Idade_de_16_anos_ou_mais_e_aceita(string nascimento)
    {
        Assert.Equal(0, (await ErrosAsync(Requests.Usuario(nascimento: DateOnly.Parse(nascimento)))).Count);
    }

    [Fact]
    public async Task Quem_ainda_nao_fez_16_anos_e_rejeitado()
    {
        var erros = await ErrosAsync(Requests.Usuario(nascimento: new DateOnly(2010, 12, 8)));

        Assert.Equal("O usuário deve ter pelo menos 16 anos.", erros["DataNascimento"][0]);
    }

    [Fact]
    public async Task Data_futura_gera_uma_unica_mensagem()
    {
        var erros = await ErrosAsync(Requests.Usuario(nascimento: new DateOnly(2026, 12, 8)));

        Assert.Single(erros["DataNascimento"]);
        Assert.Equal("A data de nascimento não pode ser futura.", erros["DataNascimento"][0]);
    }

    [Fact]
    public async Task Data_de_nascimento_ausente_nao_vira_data_minima()
    {
        var erros = await ErrosAsync(Requests.Usuario() with { DataNascimento = null });

        Assert.Equal("A data de nascimento é obrigatória.", erros["DataNascimento"][0]);
    }

    [Fact]
    public async Task A_data_de_hoje_e_a_local_e_nao_a_utc()
    {
        // 08/12/2026 01:00 UTC = 07/12/2026 22:00 em Brasília.
        var validador = new CriarUsuarioValidator(new RelogioFalso(new DateTimeOffset(2026, 12, 8, 1, 0, 0, TimeSpan.Zero)));

        var resultado = await validador.ValidateAsync(Requests.Usuario(nascimento: new DateOnly(2010, 12, 8)));

        Assert.False(resultado.IsValid);
    }

    // ---------- endereços ----------

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Lista_de_enderecos_ausente_ou_vazia_e_rejeitada(bool vazia)
    {
        var request = Requests.Usuario() with
        {
            Enderecos = vazia ? Array.Empty<CriarEnderecoRequest?>() : null
        };

        var erros = await ErrosAsync(request);

        Assert.Equal("Informe ao menos um endereço.", erros["Enderecos"][0]);
    }

    [Fact]
    public async Task Endereco_unico_nao_precisa_da_marcacao_de_principal()
    {
        var request = Requests.Usuario(enderecos: Requests.Endereco(principal: false));

        Assert.Equal(0, (await ErrosAsync(request)).Count);
    }

    [Fact]
    public async Task Varios_enderecos_exigem_exatamente_um_principal()
    {
        var nenhum = await ErrosAsync(Requests.Usuario(
            enderecos: new[] { Requests.Endereco(false), Requests.Endereco(false, numero: "200") }));
        var dois = await ErrosAsync(Requests.Usuario(
            enderecos: new[] { Requests.Endereco(true), Requests.Endereco(true, numero: "200") }));
        var um = await ErrosAsync(Requests.Usuario(
            enderecos: new[] { Requests.Endereco(false), Requests.Endereco(true, numero: "200") }));

        Assert.Equal("Informe exatamente um endereço principal.", nenhum["Enderecos"][0]);
        Assert.Equal("Informe exatamente um endereço principal.", dois["Enderecos"][0]);
        Assert.Equal(0, um.Count);
    }

    [Fact]
    public async Task Erros_do_endereco_apontam_o_indice_e_o_campo()
    {
        var request = Requests.Usuario(enderecos: new[]
        {
            Requests.Endereco(true),
            Requests.Endereco(false, cep: "123", numero: "2A")
        });

        var erros = await ErrosAsync(request);

        Assert.True(erros.ContainsKey("Enderecos[1].Cep"));
        Assert.True(erros.ContainsKey("Enderecos[1].Numero"));
        Assert.False(erros.ContainsKey("Enderecos[0].Cep"));
    }

    [Fact]
    public async Task Item_nulo_na_lista_de_enderecos_e_rejeitado_sem_estourar()
    {
        var request = Requests.Usuario(enderecos: new CriarEnderecoRequest?[] { Requests.Endereco(true), null });

        var erros = await ErrosAsync(request);

        Assert.Equal("O endereço não pode ser nulo.", erros["Enderecos[1]"][0]);
    }
}
