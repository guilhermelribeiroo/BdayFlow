using System.Diagnostics;
using System.Text.Json;
using BdayFlow.Application.Rotinas;
using BdayFlow.Infrastructure.Persistence;

namespace BdayFlow.Infrastructure.Messaging.Outbox;

/// <summary>
/// Persiste mensagens na tabela mensagens_outbox dentro da transação de banco
/// para entrega garantida e desacoplada ao RabbitMQ pelo relay do Worker.
/// </summary>
internal sealed class OutboxPublisher(
    ApplicationDbContext db,
    TimeProvider relogio,
    IOutboxSinalizador sinalizador) :
    IExecucaoRotinaPublisher,
    IEmailAniversariantePublisher
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task PublicarAsync(
        DateOnly dataReferencia,
        CancellationToken cancellationToken = default)
    {
        var correlationId = ObterCorrelationId();
        var mensagem = CriarMensagem(
            FilasAniversariantes.Execucoes,
            FilasAniversariantes.ExecucoesDeadLetter,
            new SolicitarExecucaoAniversariantes(dataReferencia),
            correlationId);

        await db.MensagensOutbox.AddAsync(mensagem, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        sinalizador.Sinalizar();
    }

    public Task PublicarAsync(
        long usuarioId,
        DateOnly dataReferencia,
        CancellationToken cancellationToken = default) =>
        PublicarLoteAsync([usuarioId], dataReferencia, cancellationToken);

    public async Task PublicarLoteAsync(
        IEnumerable<long> usuariosIds,
        DateOnly dataReferencia,
        CancellationToken cancellationToken = default)
    {
        var correlationId = ObterCorrelationId();
        var mensagens = usuariosIds
            .Select(usuarioId => CriarMensagem(
                FilasAniversariantes.Emails,
                FilasAniversariantes.EmailsDeadLetter,
                new EnviarEmailAniversariante(usuarioId, dataReferencia),
                correlationId))
            .ToList();

        if (mensagens.Count == 0)
            return;

        await db.MensagensOutbox.AddRangeAsync(mensagens, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        sinalizador.Sinalizar();
    }

    private MensagemOutbox CriarMensagem<TPayload>(
        string fila,
        string filaDeadLetter,
        TPayload payload,
        string? correlationId)
    {
        var json = JsonSerializer.Serialize(payload, JsonOptions);
        return MensagemOutbox.Criar(
            fila,
            filaDeadLetter,
            typeof(TPayload).Name,
            json,
            relogio.GetUtcNow().UtcDateTime,
            correlationId);
    }

    private static string? ObterCorrelationId() =>
        Activity.Current?.Id ?? CorrelacaoAtual.Id;
}
