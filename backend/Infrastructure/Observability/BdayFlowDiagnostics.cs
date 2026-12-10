using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace BdayFlow.Infrastructure.Observability;

public static class BdayFlowDiagnostics
{
    public const string ServiceNameApi = "bdayflow-api";
    public const string ServiceNameWorker = "bdayflow-worker";
    public const string ActivitySourceName = "BdayFlow";

    public static readonly ActivitySource ActivitySource = new(ActivitySourceName);
    public static readonly Meter Meter = new(ActivitySourceName);

    public static readonly Counter<long> OutboxPublicadas =
        Meter.CreateCounter<long>("bdayflow.outbox.publicadas", description: "Mensagens da outbox publicadas no broker.");
    public static readonly Counter<long> OutboxFalhas =
        Meter.CreateCounter<long>("bdayflow.outbox.falhas", description: "Falhas ao publicar mensagens da outbox.");
    public static readonly Counter<long> EmailsProcessados =
        Meter.CreateCounter<long>("bdayflow.emails.processados", description: "E-mails de aniversário processados.");
    public static readonly Counter<long> EmailsFalhas =
        Meter.CreateCounter<long>("bdayflow.emails.falhas", description: "Falhas no processamento de e-mails de aniversário.");
}
