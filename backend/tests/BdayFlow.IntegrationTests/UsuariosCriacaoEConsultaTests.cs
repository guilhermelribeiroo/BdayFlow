using System.Net;
using System.Net.Http.Json;
using System.Text;
using BdayFlow.IntegrationTests.Support;
using Xunit;

namespace BdayFlow.IntegrationTests;

[Collection(ColecaoApi.Nome)]
public class UsuariosCriacaoEConsultaTests
{
    private const string Rota = "/api/v1/usuarios";

    private readonly HttpClient _cliente;

    public UsuariosCriacaoEConsultaTests(AmbienteDeTeste ambiente) => _cliente = ambiente.Cliente;

    // ---------- POST: sucesso ----------

    [Fact]
    public async Task Post_valido_retorna_201_com_location_e_o_usuario_criado()
    {
        var email = Dados.EmailUnico();

        var resposta = await _cliente.PostAsJsonAsync(Rota, Dados.Usuario(email));

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        Assert.NotNull(resposta.Headers.Location);

        var corpo = await resposta.LerJsonAsync();
        Assert.True(corpo.GetProperty("id").GetInt64() > 0);
        Assert.Equal("Ana", corpo.GetProperty("nome").GetString());
        Assert.Equal(email, corpo.GetProperty("email").GetString());
        Assert.Equal("Feminino", corpo.GetProperty("genero").GetString());
        Assert.Equal("1990-05-20", corpo.GetProperty("dataNascimento").GetString());
        Assert.NotNull(corpo.GetProperty("dataCadastro").GetString());

        var endereco = corpo.GetProperty("enderecos")[0];
        Assert.True(endereco.GetProperty("id").GetInt64() > 0);
        Assert.Equal("89010000", endereco.GetProperty("cep").GetString());
        Assert.True(endereco.GetProperty("principal").GetBoolean());
    }

    [Fact]
    public async Task O_location_devolvido_leva_ao_mesmo_usuario()
    {
        var criado = await _cliente.PostAsJsonAsync(Rota, Dados.Usuario());
        var corpoCriado = await criado.LerJsonAsync();

        var consulta = await _cliente.GetAsync(criado.Headers.Location);

        Assert.Equal(HttpStatusCode.OK, consulta.StatusCode);
        var corpoConsulta = await consulta.LerJsonAsync();
        Assert.Equal(
            corpoCriado.GetProperty("id").GetInt64(),
            corpoConsulta.GetProperty("id").GetInt64());
    }

    [Fact]
    public async Task Email_e_gravado_em_minusculas_e_sem_espacos()
    {
        var sufixo = Guid.NewGuid().ToString("N");

        var resposta = await _cliente.PostAsJsonAsync(
            Rota, Dados.Usuario($"  Ana.{sufixo}@Exemplo.COM "));

        var corpo = await resposta.LerJsonAsync();
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        Assert.Equal($"ana.{sufixo}@exemplo.com", corpo.GetProperty("email").GetString());
    }

    [Fact]
    public async Task Endereco_unico_vira_o_principal_mesmo_sem_a_marcacao()
    {
        var resposta = await _cliente.PostAsJsonAsync(
            Rota, Dados.Usuario(enderecos: Dados.Endereco(principal: false)));

        var corpo = await resposta.LerJsonAsync();
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        Assert.True(corpo.GetProperty("enderecos")[0].GetProperty("principal").GetBoolean());
    }

    [Fact]
    public async Task Varios_enderecos_sao_gravados_com_o_principal_indicado()
    {
        var resposta = await _cliente.PostAsJsonAsync(Rota, Dados.Usuario(enderecos: new[]
        {
            Dados.Endereco(principal: false, numero: "100"),
            Dados.Endereco(principal: true, numero: "200")
        }));

        var corpo = await resposta.LerJsonAsync();
        var enderecos = corpo.GetProperty("enderecos").EnumerateArray().ToList();

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        Assert.Equal(2, enderecos.Count);
        var principal = Assert.Single(enderecos, e => e.GetProperty("principal").GetBoolean());
        Assert.Equal("200", principal.GetProperty("numero").GetString());
    }

    // ---------- POST: 409 ----------

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Email_repetido_retorna_409_inclusive_com_outra_caixa(bool outraCaixa)
    {
        var email = Dados.EmailUnico();
        var primeira = await _cliente.PostAsJsonAsync(Rota, Dados.Usuario(email));
        Assert.Equal(HttpStatusCode.Created, primeira.StatusCode);

        var segunda = await _cliente.PostAsJsonAsync(
            Rota, Dados.Usuario(outraCaixa ? email.ToUpperInvariant() : email));

        Assert.Equal(HttpStatusCode.Conflict, segunda.StatusCode);
        Assert.Equal("application/problem+json", segunda.Content.Headers.ContentType?.MediaType);

        var problema = await segunda.LerJsonAsync();
        Assert.Equal(409, problema.GetProperty("status").GetInt32());
        Assert.Equal("Conflito", problema.GetProperty("title").GetString());
        Assert.Equal(
            "Já existe um usuário cadastrado com este e-mail.",
            problema.GetProperty("errors").GetProperty("email")[0].GetString());
    }

    // ---------- POST: 400 ----------

    [Fact]
    public async Task Corpo_vazio_lista_todos_os_campos_obrigatorios()
    {
        var resposta = await _cliente.PostAsJsonAsync(Rota, new { });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);

        var campos = (await resposta.LerJsonAsync()).CamposComErro().OrderBy(c => c);
        Assert.Equal(
            new[] { "dataNascimento", "email", "enderecos", "genero", "nome", "sobrenome" },
            campos);
    }

    [Fact]
    public async Task Erro_em_endereco_aponta_o_indice_e_o_campo_com_mensagem_em_portugues()
    {
        var resposta = await _cliente.PostAsJsonAsync(Rota, Dados.Usuario(enderecos: new[]
        {
            Dados.Endereco(principal: true),
            Dados.Endereco(principal: false, cep: "123", numero: "2A")
        }));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);

        var problema = await resposta.LerJsonAsync();
        var erros = problema.GetProperty("errors");

        Assert.Equal(
            "O CEP deve conter exatamente 8 dígitos, sem máscara.",
            erros.GetProperty("enderecos[1].cep")[0].GetString());
        Assert.Equal(
            "O número deve conter somente dígitos.",
            erros.GetProperty("enderecos[1].numero")[0].GetString());
    }

    [Fact]
    public async Task Menor_de_16_anos_retorna_400_no_campo_data_de_nascimento()
    {
        var quinzeAnos = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-15).ToString("yyyy-MM-dd");

        var resposta = await _cliente.PostAsJsonAsync(Rota, Dados.Usuario(dataNascimento: quinzeAnos));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Contains("dataNascimento", (await resposta.LerJsonAsync()).CamposComErro());
    }

    [Fact]
    public async Task Data_de_nascimento_futura_retorna_400()
    {
        var futura = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2).ToString("yyyy-MM-dd");

        var resposta = await _cliente.PostAsJsonAsync(Rota, Dados.Usuario(dataNascimento: futura));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Contains("dataNascimento", (await resposta.LerJsonAsync()).CamposComErro());
    }

    [Fact]
    public async Task Varios_enderecos_sem_principal_retornam_400()
    {
        var resposta = await _cliente.PostAsJsonAsync(Rota, Dados.Usuario(enderecos: new[]
        {
            Dados.Endereco(principal: false, numero: "100"),
            Dados.Endereco(principal: false, numero: "200")
        }));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Contains("enderecos", (await resposta.LerJsonAsync()).CamposComErro());
    }

    [Fact]
    public async Task Genero_inexistente_retorna_400_com_mensagem_em_portugues()
    {
        var resposta = await _cliente.PostAsJsonAsync(Rota, Dados.Usuario(genero: "Marciano"));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);

        var problema = await resposta.LerJsonAsync();
        Assert.Equal(
            "Valor inválido ou em formato incorreto.",
            problema.GetProperty("errors").GetProperty("genero")[0].GetString());
    }

    [Fact]
    public async Task Post_sem_corpo_retorna_400_com_a_mensagem_em_portugues()
    {
        var resposta = await _cliente.PostAsync(
            Rota, new StringContent(string.Empty, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);

        var problema = await resposta.LerJsonAsync();
        Assert.Equal(
            "O corpo da requisição é obrigatório.",
            problema.GetProperty("errors").GetProperty("corpo")[0].GetString());
    }

    [Fact]
    public async Task Json_malformado_retorna_400_sem_texto_do_framework()
    {
        var resposta = await _cliente.PostAsync(
            Rota, new StringContent("{\"nome\":", Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);

        var problema = await resposta.LerJsonAsync();
        var texto = problema.GetRawText();

        Assert.Contains("Valor inválido ou em formato incorreto.", texto);
        Assert.DoesNotContain("JSON value", texto, StringComparison.OrdinalIgnoreCase);
    }

    // ---------- GET ----------

    [Fact]
    public async Task Get_de_usuario_existente_traz_todos_os_enderecos()
    {
        var criado = await _cliente.PostAsJsonAsync(Rota, Dados.Usuario(enderecos: new[]
        {
            Dados.Endereco(principal: true, numero: "100"),
            Dados.Endereco(principal: false, numero: "200")
        }));
        var id = (await criado.LerJsonAsync()).GetProperty("id").GetInt64();

        var consulta = await _cliente.GetAsync($"{Rota}/{id}");

        Assert.Equal(HttpStatusCode.OK, consulta.StatusCode);
        var corpo = await consulta.LerJsonAsync();
        Assert.Equal(2, corpo.GetProperty("enderecos").GetArrayLength());
    }

    [Fact]
    public async Task Get_de_usuario_inexistente_retorna_404_em_problem_details()
    {
        var resposta = await _cliente.GetAsync($"{Rota}/999999999");

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);

        var problema = await resposta.LerJsonAsync();
        Assert.Equal(404, problema.GetProperty("status").GetInt32());
        Assert.Equal("Usuário não encontrado.", problema.GetProperty("detail").GetString());
    }
}
