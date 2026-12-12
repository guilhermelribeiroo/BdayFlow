using System.Text.Json;
using BdayFlow.API.ErrorHandling;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.AspNetCore.Routing;
using Xunit;

namespace BdayFlow.API.Tests;

public class ErrosDeModeloTests
{
    [Fact]
    public void Mensagens_de_binding_saem_em_portugues()
    {
        var mensagens = new DefaultModelBindingMessageProvider();

        ErrosDeModelo.LocalizarMensagensDeBinding(mensagens);

        Assert.Equal(ErrosDeModelo.CorpoObrigatorio, mensagens.MissingRequestBodyRequiredValueAccessor());
        Assert.Equal("O campo 'Nome' é obrigatório.", mensagens.ValueMustNotBeNullAccessor("Nome"));
        Assert.Equal("O campo 'Pagina' deve ser numérico.", mensagens.ValueMustBeANumberAccessor("Pagina"));
        Assert.Equal(
            "O valor 'x' é inválido para o campo 'Pagina'.",
            mensagens.AttemptedValueIsInvalidAccessor("x", "Pagina"));
    }

    [Fact]
    public async Task Corpo_ausente_usa_a_mensagem_em_portugues()
    {
        var problema = await CriarProblemaAsync(("", null, ErrosDeModelo.CorpoObrigatorio));

        Assert.Equal(
            ErrosDeModelo.CorpoObrigatorio,
            problema.GetProperty("errors").GetProperty("corpo")[0].GetString());
    }

    [Fact]
    public async Task Json_malformado_vira_mensagem_generica_em_portugues()
    {
        var problema = await CriarProblemaAsync(
            ("$.genero", new JsonException("The JSON value could not be converted to Genero."), null));

        Assert.Equal(
            ErrosDeModelo.ValorInvalido,
            problema.GetProperty("errors").GetProperty("genero")[0].GetString());
    }

    [Fact]
    public async Task Mensagem_de_binding_localizada_e_preservada()
    {
        var problema = await CriarProblemaAsync(
            ("Pagina", null, "O valor 'abc' deve ser numérico."));

        Assert.Equal(
            "O valor 'abc' deve ser numérico.",
            problema.GetProperty("errors").GetProperty("pagina")[0].GetString());
    }

    [Fact]
    public async Task Erro_sem_mensagem_nem_excecao_vira_generico_em_portugues()
    {
        var problema = await CriarProblemaAsync(("$.x", null, null));

        Assert.Equal(
            ErrosDeModelo.ValorInvalido,
            problema.GetProperty("errors").GetProperty("x")[0].GetString());
    }

    private static async Task<JsonElement> CriarProblemaAsync(
        params (string Campo, Exception? Excecao, string? Mensagem)[] erros)
    {
        var http = new DefaultHttpContext();
        http.Request.Path = "/api/v1/usuarios";
        http.Response.Body = new MemoryStream();

        var contexto = new ActionContext(
            http, new RouteData(), new ActionDescriptor(), new ModelStateDictionary());
        var metadata = new EmptyModelMetadataProvider().GetMetadataForType(typeof(string));

        foreach (var (campo, excecao, mensagem) in erros)
        {
            if (excecao is not null)
                contexto.ModelState.AddModelError(campo, excecao, metadata);
            else if (mensagem is not null)
                contexto.ModelState.AddModelError(campo, mensagem);
            else
                contexto.ModelState.AddModelError(campo, string.Empty);
        }

        await ErrosDeModelo.CriarResposta(contexto).ExecuteResultAsync(contexto);

        http.Response.Body.Position = 0;
        using var documento = await JsonDocument.ParseAsync(http.Response.Body);
        return documento.RootElement.Clone();
    }
}
