using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace BdayFlow.Infrastructure.Observability;

public static class BdayFlowDiagnostics
{
    public const string ServiceNameApi = "bdayflow-api";
    public const string ServiceNameWorker = "bdayflow-worker";
    public const string ActivitySourceName = "BdayFlow";

    // Nomes dos instrumentos (OpenTelemetry) e dos séries exportadas pelo Prometheus.
    // O exporter converte '.' em '_' e acrescenta '_total' aos counters. Os painéis do
    // Grafana (observability/grafana/dashboards) devem usar exatamente os nomes
    // *Prometheus abaixo; MetricasObservabilidadeTests falha se um lado mudar sozinho.
    public const string OutboxPublicadasInstrumento = "bdayflow.outbox.publicadas";
    public const string OutboxPublicadasPrometheus = "bdayflow_outbox_publicadas_total";
    public const string OutboxFalhasInstrumento = "bdayflow.outbox.falhas";
    public const string OutboxFalhasPrometheus = "bdayflow_outbox_falhas_total";
    public const string EmailsProcessadosInstrumento = "bdayflow.emails.processados";
    public const string EmailsProcessadosPrometheus = "bdayflow_emails_processados_total";
    public const string EmailsFalhasInstrumento = "bdayflow.emails.falhas";
    public const string EmailsFalhasPrometheus = "bdayflow_emails_falhas_total";

    public static IReadOnlyDictionary<string, string> NomesPrometheus { get; } =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [OutboxPublicadasInstrumento] = OutboxPublicadasPrometheus,
            [OutboxFalhasInstrumento] = OutboxFalhasPrometheus,
            [EmailsProcessadosInstrumento] = EmailsProcessadosPrometheus,
            [EmailsFalhasInstrumento] = EmailsFalhasPrometheus
        };

    public static readonly ActivitySource ActivitySource = new(ActivitySourceName);
    public static readonly Meter Meter = new(ActivitySourceName);

    public static readonly Counter<long> OutboxPublicadas =
        Meter.CreateCounter<long>(OutboxPublicadasInstrumento, description: "Mensagens da outbox publicadas no broker.");
    public static readonly Counter<long> OutboxFalhas =
        Meter.CreateCounter<long>(OutboxFalhasInstrumento, description: "Falhas ao publicar mensagens da outbox.");
    public static readonly Counter<long> EmailsProcessados =
        Meter.CreateCounter<long>(EmailsProcessadosInstrumento, description: "E-mails de aniversário processados.");
    public static readonly Counter<long> EmailsFalhas =
        Meter.CreateCounter<long>(EmailsFalhasInstrumento, description: "Falhas no processamento de e-mails de aniversário.");
}
