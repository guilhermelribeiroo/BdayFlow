using System.Text.Json;
using System.Text.RegularExpressions;
using BdayFlow.Infrastructure.Observability;
using Xunit;

namespace BdayFlow.API.Tests;

/// <summary>
/// Trava a convenção implícita da exportação Prometheus: os nomes dos instrumentos
/// viram <c>nome_com_underscores_total</c>, e o dashboard consulta exatamente esses
/// nomes. Um rename de um lado só falha aqui, em vez de esvaziar os painéis em silêncio.
/// </summary>
public class MetricasObservabilidadeTests
{
    [Fact]
    public void Nomes_exportados_seguem_a_convencao_do_prometheus()
    {
        foreach (var (instrumento, prometheus) in BdayFlowDiagnostics.NomesPrometheus)
            Assert.Equal(InstrumentoParaPrometheus(instrumento), prometheus);
    }

    [Fact]
    public void Dashboard_usa_apenas_metricas_mapeadas()
    {
        var referenciadas = MetricasDoDashboard();

        Assert.NotEmpty(referenciadas);
        Assert.All(referenciadas, metrica =>
            Assert.Contains(metrica, BdayFlowDiagnostics.NomesPrometheus.Values));
    }

    [Fact]
    public void Todas_as_metricas_mapeadas_aparecem_no_dashboard()
    {
        var referenciadas = MetricasDoDashboard();

        Assert.All(BdayFlowDiagnostics.NomesPrometheus.Values, metrica =>
            Assert.Contains(metrica, referenciadas));
    }

    private static string[] MetricasDoDashboard()
    {
        var caminho = CaminhoDoRepo("observability/grafana/dashboards/bdayflow-overview.json");
        using var documento = JsonDocument.Parse(File.ReadAllText(caminho));

        var expressoes = new List<string>();
        ColetarExpressoes(documento.RootElement, expressoes);

        return expressoes
            .SelectMany(expressao => Regex.Matches(expressao, @"\bbdayflow_[a-z_]+\b").Select(m => m.Value))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    private static void ColetarExpressoes(JsonElement elemento, List<string> expressoes)
    {
        switch (elemento.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var propriedade in elemento.EnumerateObject())
                {
                    if (propriedade.NameEquals("expr") && propriedade.Value.ValueKind == JsonValueKind.String)
                        expressoes.Add(propriedade.Value.GetString()!);
                    else
                        ColetarExpressoes(propriedade.Value, expressoes);
                }

                break;
            case JsonValueKind.Array:
                foreach (var item in elemento.EnumerateArray())
                    ColetarExpressoes(item, expressoes);

                break;
        }
    }

    private static string InstrumentoParaPrometheus(string instrumento) =>
        instrumento.Replace('.', '_') + "_total";

    private static string CaminhoDoRepo(string relativo)
    {
        var diretorio = new DirectoryInfo(AppContext.BaseDirectory);

        while (diretorio is not null && !File.Exists(Path.Combine(diretorio.FullName, "docker-compose.yml")))
            diretorio = diretorio.Parent;

        if (diretorio is null)
            throw new InvalidOperationException("Raiz do repositório não encontrada a partir de " + AppContext.BaseDirectory);

        return Path.Combine(diretorio.FullName, relativo);
    }
}
