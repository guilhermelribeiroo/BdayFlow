using System.Net;
using System.Net.Http.Json;
using BdayFlow.Application.Rotinas;
using BdayFlow.Domain.Entities;
using BdayFlow.Domain.Exceptions;
using BdayFlow.Infrastructure.Persistence;
using BdayFlow.IntegrationTests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BdayFlow.IntegrationTests;

[Collection(ColecaoApi.Nome)]
public class UsuariosGerenciamentoTests
{
    private const string RotaUsuarios = "/api/v1/usuarios";
    private readonly AmbienteDeTeste _ambiente;
    private readonly HttpClient _cliente;

    public UsuariosGerenciamentoTests(AmbienteDeTeste ambiente)
    {
        _ambiente = ambiente;
        _cliente = ambiente.Cliente;
    }

    [Fact]
    public async Task Listagem_filtra_por_email_e_retorna_metadados_de_paginacao()
    {
        var email = Dados.EmailUnico();
        var criado = await _cliente.PostAsJsonAsync(RotaUsuarios, Dados.Usuario(email));
        Assert.Equal(HttpStatusCode.Created, criado.StatusCode);

        var resposta = await _cliente.GetAsync(
            $"{RotaUsuarios}?email={Uri.EscapeDataString(email)}&pagina=1&tamanhoPagina=1");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var pagina = await resposta.LerJsonAsync();
        Assert.Equal(1, pagina.GetProperty("pagina").GetInt32());
        Assert.Equal(1, pagina.GetProperty("tamanhoPagina").GetInt32());
        Assert.Equal(1, pagina.GetProperty("total").GetInt32());
        Assert.Equal(email, pagina.GetProperty("items")[0].GetProperty("email").GetString());
    }

    [Fact]
    public async Task Atualizacao_altera_dados_pessoais_sem_alterar_enderecos()
    {
        var criado = await _cliente.PostAsJsonAsync(RotaUsuarios, Dados.Usuario());
        var corpoCriado = await criado.LerJsonAsync();
        var id = corpoCriado.GetProperty("id").GetInt64();
        var enderecoId = corpoCriado
            .GetProperty("enderecos")[0].GetProperty("id").GetInt64();

        var resposta = await _cliente.PutAsJsonAsync($"{RotaUsuarios}/{id}", new
        {
            nome = "Maria",
            sobrenome = "Souza",
            email = Dados.EmailUnico(),
            genero = "Outro",
            dataNascimento = "1985-01-02"
        });

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var atualizado = await resposta.LerJsonAsync();
        Assert.Equal("Maria", atualizado.GetProperty("nome").GetString());
        Assert.Equal(enderecoId, atualizado.GetProperty("enderecos")[0].GetProperty("id").GetInt64());
        Assert.NotNull(atualizado.GetProperty("dataAtualizacao").GetString());
    }

    [Fact]
    public async Task Enderecos_podem_ser_adicionados_atualizados_e_removidos()
    {
        var criado = await _cliente.PostAsJsonAsync(RotaUsuarios, Dados.Usuario());
        var usuario = await criado.LerJsonAsync();
        var usuarioId = usuario.GetProperty("id").GetInt64();
        var enderecoAnteriorId = usuario.GetProperty("enderecos")[0].GetProperty("id").GetInt64();

        var adicionado = await _cliente.PostAsJsonAsync(
            $"{RotaUsuarios}/{usuarioId}/enderecos",
            Dados.Endereco(principal: true, numero: "200"));

        Assert.Equal(HttpStatusCode.Created, adicionado.StatusCode);
        var enderecoNovo = await adicionado.LerJsonAsync();
        var enderecoNovoId = enderecoNovo.GetProperty("id").GetInt64();
        Assert.True(enderecoNovo.GetProperty("principal").GetBoolean());

        var usuarioAtualizado = await (await _cliente.GetAsync($"{RotaUsuarios}/{usuarioId}")).LerJsonAsync();
        var enderecos = usuarioAtualizado.GetProperty("enderecos").EnumerateArray().ToList();
        Assert.False(enderecos.Single(e => e.GetProperty("id").GetInt64() == enderecoAnteriorId)
            .GetProperty("principal").GetBoolean());

        var atualizado = await _cliente.PutAsJsonAsync(
            $"{RotaUsuarios}/{usuarioId}/enderecos/{enderecoNovoId}",
            Dados.Endereco(principal: true, cep: "01001000", numero: "300"));
        Assert.Equal(HttpStatusCode.OK, atualizado.StatusCode);
        Assert.Equal("01001000", (await atualizado.LerJsonAsync()).GetProperty("cep").GetString());

        var removido = await _cliente.DeleteAsync(
            $"{RotaUsuarios}/{usuarioId}/enderecos/{enderecoAnteriorId}");
        Assert.Equal(HttpStatusCode.NoContent, removido.StatusCode);

        var unicoEndereco = await _cliente.DeleteAsync(
            $"{RotaUsuarios}/{usuarioId}/enderecos/{enderecoNovoId}");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unicoEndereco.StatusCode);
    }

    [Fact]
    public async Task Remover_usuario_exclui_o_recurso()
    {
        var criado = await _cliente.PostAsJsonAsync(RotaUsuarios, Dados.Usuario());
        var id = (await criado.LerJsonAsync()).GetProperty("id").GetInt64();

        var removido = await _cliente.DeleteAsync($"{RotaUsuarios}/{id}");
        var consulta = await _cliente.GetAsync($"{RotaUsuarios}/{id}");

        Assert.Equal(HttpStatusCode.NoContent, removido.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, consulta.StatusCode);
    }

    [Fact]
    public async Task Promover_endereco_de_id_menor_para_principal_troca_sem_violacao_de_indice()
    {
        var criado = await _cliente.PostAsJsonAsync(RotaUsuarios, Dados.Usuario(enderecos: new[]
        {
            Dados.Endereco(principal: false, numero: "100"),
            Dados.Endereco(principal: true, numero: "200")
        }));
        Assert.Equal(HttpStatusCode.Created, criado.StatusCode);

        var usuario = await criado.LerJsonAsync();
        var usuarioId = usuario.GetProperty("id").GetInt64();
        var enderecos = usuario.GetProperty("enderecos").EnumerateArray()
            .OrderBy(e => e.GetProperty("id").GetInt64())
            .ToList();
        var primeiroId = enderecos[0].GetProperty("id").GetInt64();
        var segundoId = enderecos[1].GetProperty("id").GetInt64();
        Assert.False(enderecos[0].GetProperty("principal").GetBoolean());
        Assert.True(enderecos[1].GetProperty("principal").GetBoolean());

        var promovido = await _cliente.PutAsJsonAsync(
            $"{RotaUsuarios}/{usuarioId}/enderecos/{primeiroId}",
            Dados.Endereco(principal: true, numero: "100"));
        Assert.Equal(HttpStatusCode.OK, promovido.StatusCode);
        Assert.True((await promovido.LerJsonAsync()).GetProperty("principal").GetBoolean());

        var usuarioAtualizado = await (await _cliente.GetAsync($"{RotaUsuarios}/{usuarioId}")).LerJsonAsync();
        var enderecosAtualizados = usuarioAtualizado.GetProperty("enderecos").EnumerateArray().ToList();
        Assert.True(enderecosAtualizados.Single(e => e.GetProperty("id").GetInt64() == primeiroId)
            .GetProperty("principal").GetBoolean());
        Assert.False(enderecosAtualizados.Single(e => e.GetProperty("id").GetInt64() == segundoId)
            .GetProperty("principal").GetBoolean());
    }

    [Fact]
    public async Task Listagem_escapa_curingas_like_e_valida_limite_de_pagina()
    {
        var email = Dados.EmailUnico();
        var criado = await _cliente.PostAsJsonAsync(RotaUsuarios, Dados.Usuario(email));
        Assert.Equal(HttpStatusCode.Created, criado.StatusCode);

        var curinga = await _cliente.GetAsync($"{RotaUsuarios}?email={Uri.EscapeDataString("%")}");
        Assert.Equal(HttpStatusCode.OK, curinga.StatusCode);
        var paginaCuringa = await curinga.LerJsonAsync();
        Assert.Equal(0, paginaCuringa.GetProperty("total").GetInt32());

        var paginaExcedida = await _cliente.GetAsync($"{RotaUsuarios}?pagina=2147483647");
        Assert.Equal(HttpStatusCode.BadRequest, paginaExcedida.StatusCode);
    }

    [Fact]
    public async Task Pagina_nao_numerica_retorna_400_com_mensagem_em_portugues()
    {
        var resposta = await _cliente.GetAsync($"{RotaUsuarios}?pagina=abc");

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);

        var problema = await resposta.LerJsonAsync();
        var mensagem = problema.GetProperty("errors").GetProperty("pagina")[0].GetString();

        Assert.Equal("O valor 'abc' é inválido.", mensagem);
    }

    [Fact]
    public async Task OpenApi_expoe_exemplos_e_respostas_esperadas()
    {
        var resposta = await _cliente.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        var doc = await resposta.LerJsonAsync();
        var postUsuarios = doc
            .GetProperty("paths")
            .GetProperty("/api/v1/usuarios")
            .GetProperty("post");

        Assert.True(postUsuarios
            .GetProperty("requestBody")
            .GetProperty("content")
            .GetProperty("application/json")
            .TryGetProperty("example", out _));

        var responses = postUsuarios.GetProperty("responses");
        foreach (var status in new[] { "201", "400", "409", "422", "500" })
            Assert.True(responses.TryGetProperty(status, out _), $"Status {status} ausente no OpenAPI.");
    }

    [Fact]
    public async Task OpenApi_exemplos_de_erro_variam_por_endpoint()
    {
        var doc = await (await _cliente.GetAsync("/openapi/v1.json")).LerJsonAsync();
        var paths = doc.GetProperty("paths");

        var erro400Listagem = paths
            .GetProperty("/api/v1/usuarios")
            .GetProperty("get")
            .GetProperty("responses")
            .GetProperty("400")
            .GetProperty("content")
            .GetProperty("application/json")
            .GetProperty("example")
            .GetProperty("errors");
        Assert.True(
            erro400Listagem.TryGetProperty("pagina", out _),
            "O 400 da listagem deve exemplificar validação de query (pagina), não de corpo.");

        var respostasEndereco = paths
            .GetProperty("/api/v1/usuarios/{id}/enderecos/{enderecoId}")
            .GetProperty("delete")
            .GetProperty("responses");

        Assert.Equal(
            Usuario.MensagemRemoverUnicoEndereco,
            respostasEndereco
                .GetProperty("422")
                .GetProperty("content")
                .GetProperty("application/json")
                .GetProperty("example")
                .GetProperty("detail")
                .GetString());

        Assert.Equal(
            NaoEncontradoException.MensagemEnderecoNaoEncontrado,
            respostasEndereco
                .GetProperty("404")
                .GetProperty("content")
                .GetProperty("application/json")
                .GetProperty("example")
                .GetProperty("detail")
                .GetString());
    }

    [Fact]
    public async Task Execucao_sob_demanda_persiste_solicitacao_na_outbox_sem_depender_do_broker()
    {
        var resposta = await _cliente.PostAsJsonAsync(
            "/api/v1/rotinas/aniversariantes/execucoes",
            new { data = "2026-12-10" });

        Assert.Equal(HttpStatusCode.Accepted, resposta.StatusCode);

        using var escopo = _ambiente.Services.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var pendentes = await db.MensagensOutbox
            .AsNoTracking()
            .Where(m => m.Fila == FilasAniversariantes.Execucoes && m.ProcessadoEm == null)
            .ToListAsync();

        Assert.Contains(pendentes, m => m.Payload.Contains("2026-12-10", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Historico_de_notificacoes_retorna_pagina_vazia_quando_nao_ha_registros()
    {
        var resposta = await _cliente.GetAsync("/api/v1/notificacoes?pagina=1&tamanhoPagina=10");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var pagina = await resposta.LerJsonAsync();
        Assert.Empty(pagina.GetProperty("items").EnumerateArray());
        Assert.Equal(0, pagina.GetProperty("total").GetInt32());
    }
}
