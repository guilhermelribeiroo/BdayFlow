using BdayFlow.API.ErrorHandling;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BdayFlow.API.Tests;

public class ProblemasHttpTests
{
    [Theory]
    [InlineData(null, "corpo")]
    [InlineData("", "corpo")]
    [InlineData("$", "corpo")]
    [InlineData("Enderecos[0].Cep", "enderecos[0].cep")]
    [InlineData("$.enderecos[0].cep", "enderecos[0].cep")]
    [InlineData("Pagina", "pagina")]
    [InlineData("DataNascimento", "dataNascimento")]
    [InlineData("UF", "uf")]
    [InlineData("CEP", "cep")]
    public void Nome_do_campo_usa_a_politica_camelCase_do_json(string? caminho, string esperado) =>
        Assert.Equal(esperado, ProblemasHttp.NomeDoCampo(caminho));

    [Theory]
    [InlineData(400, "Requisição inválida")]
    [InlineData(401, "Não autenticado")]
    [InlineData(403, "Acesso negado")]
    [InlineData(404, "Recurso não encontrado")]
    [InlineData(405, "Método não permitido")]
    [InlineData(406, "Formato não aceito")]
    [InlineData(408, "Tempo esgotado")]
    [InlineData(409, "Conflito")]
    [InlineData(413, "Conteúdo muito grande")]
    [InlineData(415, "Tipo de conteúdo não suportado")]
    [InlineData(422, "Regra de negócio violada")]
    [InlineData(429, "Muitas requisições")]
    [InlineData(500, "Erro interno")]
    [InlineData(502, "Falha no gateway")]
    [InlineData(503, "Serviço indisponível")]
    [InlineData(504, "Tempo esgotado no gateway")]
    public void Traduzir_normaliza_o_titulo_em_portugues(int status, string titulo)
    {
        var problema = Traduzir(status, detalhe: "detalhe do framework");

        Assert.Equal(titulo, problema.Title);
        // Detalhe trazido pelo framework é preservado.
        Assert.Equal("detalhe do framework", problema.Detail);
    }

    [Fact]
    public void Traduzir_preenche_o_detalhe_quando_o_framework_nao_trouxe()
    {
        var problema = Traduzir(404, detalhe: null);

        Assert.Equal("Recurso não encontrado", problema.Title);
        Assert.Equal("O recurso solicitado não existe.", problema.Detail);
    }

    [Fact]
    public void Traduzir_sempre_inclui_instance_e_trace_id()
    {
        var http = new DefaultHttpContext();
        http.Request.Path = "/api/v1/usuarios/1";
        http.TraceIdentifier = "trace-123";

        var problema = new ProblemDetails { Status = 400 };
        ProblemasHttp.Traduzir(new ProblemDetailsContext { HttpContext = http, ProblemDetails = problema });

        Assert.Equal("/api/v1/usuarios/1", problema.Instance);
        Assert.Equal("trace-123", problema.Extensions["traceId"]);
    }

    [Fact]
    public void Traduzir_usa_fallback_em_portugues_para_status_desconhecido()
    {
        var problema = Traduzir(418, detalhe: null);

        Assert.Equal("Erro inesperado", problema.Title);
        Assert.Equal("Ocorreu um erro inesperado.", problema.Detail);
    }

    private static ProblemDetails Traduzir(int status, string? detalhe)
    {
        var problema = new ProblemDetails { Status = status, Detail = detalhe };
        ProblemasHttp.Traduzir(new ProblemDetailsContext
        {
            HttpContext = new DefaultHttpContext(),
            ProblemDetails = problema
        });
        return problema;
    }
}
