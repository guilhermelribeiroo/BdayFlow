namespace BdayFlow.Infrastructure.Messaging.Outbox;

/// <summary>
/// Carrega o correlation/trace id do contexto atual para fluxos que não têm HttpContext/Activity.
/// </summary>
public static class CorrelacaoAtual
{
    private static readonly AsyncLocal<string?> Valor = new();

    public static string? Id
    {
        get => Valor.Value;
        set => Valor.Value = value;
    }

    public static IDisposable AbrirEscopo(string? correlationId)
    {
        var anterior = Valor.Value;
        Valor.Value = string.IsNullOrWhiteSpace(correlationId) ? anterior : correlationId;
        return new Escopo(anterior);
    }

    private sealed class Escopo(string? anterior) : IDisposable
    {
        public void Dispose() => Valor.Value = anterior;
    }
}
