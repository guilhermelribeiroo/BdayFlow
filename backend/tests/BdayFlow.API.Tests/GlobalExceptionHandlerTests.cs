using System.Text.Json;
using BdayFlow.API.ErrorHandling;
using BdayFlow.Domain.Exceptions;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BdayFlow.API.Tests;

public class GlobalExceptionHandlerTests
{
    private static async Task<(int Status, string? ContentType, JsonElement Corpo)> TratarAsync(Exception excecao)
    {
        var contexto = new DefaultHttpContext();
        contexto.Request.Path = "/api/v1/usuarios/1";
        contexto.TraceIdentifier = "trace-123";
        contexto.Response.Body = new MemoryStream();

        var handler = new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance);

        var tratada = await handler.TryHandleAsync(contexto, excecao, CancellationToken.None);

        Assert.True(tratada);

        contexto.Response.Body.Position = 0;
        using var documento = await JsonDocument.ParseAsync(contexto.Response.Body);

        return (contexto.Response.StatusCode, contexto.Response.ContentType, documento.RootElement.Clone());
    }

    [Fact]
    public async Task Erro_de_validacao_vira_400_com_os_campos_em_camelCase()
    {
        var excecao = new ValidationException(new[]
        {
            new ValidationFailure("Nome", "O nome é obrigatório."),
            new ValidationFailure("Nome", "O nome deve ter no máximo 100 caracteres."),
            new ValidationFailure("Enderecos[0].Cep", "O CEP deve conter 8 dígitos.")
        });

        var (status, contentType, corpo) = await TratarAsync(excecao);

        Assert.Equal(400, status);
        Assert.Contains("application/problem+json", contentType);
        Assert.Equal("Dados de entrada inválidos", corpo.GetProperty("title").GetString());

        var erros = corpo.GetProperty("errors");
        Assert.Equal(2, erros.GetProperty("nome").GetArrayLength());
        Assert.Equal("O nome é obrigatório.", erros.GetProperty("nome")[0].GetString());
        Assert.Equal("O CEP deve conter 8 dígitos.", erros.GetProperty("enderecos[0].cep")[0].GetString());
    }

    [Fact]
    public async Task Nao_encontrado_vira_404()
    {
        var (status, _, corpo) = await TratarAsync(new NaoEncontradoException("Usuário não encontrado."));

        Assert.Equal(404, status);
        Assert.Equal("Recurso não encontrado", corpo.GetProperty("title").GetString());
        Assert.Equal("Usuário não encontrado.", corpo.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Conflito_vira_409()
    {
        var (status, _, corpo) = await TratarAsync(new ConflitoException("Já existe um usuário com este e-mail."));

        Assert.Equal(409, status);
        Assert.Equal("Conflito", corpo.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Regra_de_negocio_vira_422()
    {
        var (status, _, corpo) = await TratarAsync(
            new DomainException("Não é permitido remover o único endereço do usuário."));

        Assert.Equal(422, status);
        Assert.Equal("Regra de negócio violada", corpo.GetProperty("title").GetString());
        Assert.Equal(
            "Não é permitido remover o único endereço do usuário.",
            corpo.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Erro_inesperado_vira_500_sem_vazar_detalhes_internos()
    {
        var (status, _, corpo) = await TratarAsync(
            new InvalidOperationException("Host=db;Password=segredo falhou"));

        Assert.Equal(500, status);
        Assert.Equal("Erro interno", corpo.GetProperty("title").GetString());

        var texto = corpo.GetRawText();
        Assert.False(texto.Contains("segredo"));
        Assert.False(texto.Contains("Host=db"));
    }

    [Fact]
    public async Task Toda_resposta_traz_instance_e_trace_id()
    {
        var (_, _, corpo) = await TratarAsync(new ConflitoException("x"));

        Assert.Equal("/api/v1/usuarios/1", corpo.GetProperty("instance").GetString());
        Assert.Equal("trace-123", corpo.GetProperty("traceId").GetString());
    }

    [Fact]
    public async Task Conflito_de_email_retorna_409_com_errors_no_campo()
    {
        var (status, _, corpo) = await TratarAsync(ConflitoException.EmailJaCadastrado());

        Assert.Equal(409, status);
        Assert.Equal("Conflito", corpo.GetProperty("title").GetString());
        Assert.Equal("Já existe um usuário cadastrado com este e-mail.", corpo.GetProperty("detail").GetString());
        Assert.Equal("Já existe um usuário cadastrado com este e-mail.",
            corpo.GetProperty("errors").GetProperty("email")[0].ToString());
    }
}
