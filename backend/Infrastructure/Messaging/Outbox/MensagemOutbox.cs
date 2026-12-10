namespace BdayFlow.Infrastructure.Messaging.Outbox;

public sealed class MensagemOutbox
{
    public const int TamanhoMaximoFila = 150;
    public const int TamanhoMaximoTipo = 120;
    public const int TamanhoMaximoCorrelationId = 100;

    public Guid Id { get; private set; }
    public string Fila { get; private set; } = null!;
    public string FilaDeadLetter { get; private set; } = null!;
    public string Tipo { get; private set; } = null!;
    public string Payload { get; private set; } = null!;
    public string? CorrelationId { get; private set; }
    public DateTime CriadoEm { get; private set; }
    public DateTime? ProcessadoEm { get; private set; }
    public int Tentativas { get; private set; }
    public string? UltimoErro { get; private set; }

    private MensagemOutbox() { }

    public static MensagemOutbox Criar(
        string fila,
        string filaDeadLetter,
        string tipo,
        string payload,
        DateTime criadoEmUtc,
        string? correlationId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fila);
        ArgumentException.ThrowIfNullOrWhiteSpace(filaDeadLetter);
        ArgumentException.ThrowIfNullOrWhiteSpace(tipo);
        ArgumentException.ThrowIfNullOrWhiteSpace(payload);

        if (correlationId is { Length: > TamanhoMaximoCorrelationId })
            correlationId = correlationId[..TamanhoMaximoCorrelationId];

        return new MensagemOutbox
        {
            Id = Guid.CreateVersion7(),
            Fila = fila,
            FilaDeadLetter = filaDeadLetter,
            Tipo = tipo,
            Payload = payload,
            CorrelationId = string.IsNullOrWhiteSpace(correlationId) ? null : correlationId,
            CriadoEm = criadoEmUtc
        };
    }

    public void MarcarProcessada(DateTime processadoEmUtc)
    {
        Tentativas++;
        ProcessadoEm = processadoEmUtc;
        UltimoErro = null;
    }

    public void RegistrarFalha(string erro)
    {
        Tentativas++;
        UltimoErro = string.IsNullOrWhiteSpace(erro) ? "Erro desconhecido ao publicar no broker." : erro;
    }
}
