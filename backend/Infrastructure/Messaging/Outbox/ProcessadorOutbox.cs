using System.Diagnostics;
using System.Text;
using BdayFlow.Infrastructure.Observability;
using BdayFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BdayFlow.Infrastructure.Messaging.Outbox;

public sealed class ProcessadorOutbox(
    ApplicationDbContext db,
    IPublicadorBroker broker,
    TimeProvider relogio,
    ILogger<ProcessadorOutbox> logger)
{
    public async Task<ResultadoLoteOutbox> ProcessarLoteAsync(
        int tamanhoLote,
        CancellationToken cancellationToken = default)
    {
        var relacional = db.Database.IsRelational();
        await using var transacao = relacional
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        var pendentes = relacional
            ? await db.MensagensOutbox
                .FromSqlInterpolated($"""
                    SELECT id, fila, fila_dead_letter, tipo, payload, correlation_id, criado_em, processado_em, tentativas, ultimo_erro
                    FROM mensagens_outbox
                    WHERE processado_em IS NULL
                    ORDER BY criado_em
                    LIMIT {tamanhoLote}
                    FOR UPDATE SKIP LOCKED
                    """)
                .ToListAsync(cancellationToken)
            : await db.MensagensOutbox
                .Where(m => m.ProcessadoEm == null)
                .OrderBy(m => m.CriadoEm)
                .Take(tamanhoLote)
                .ToListAsync(cancellationToken);

        if (pendentes.Count == 0)
        {
            if (transacao is not null)
                await transacao.CommitAsync(cancellationToken);

            return new ResultadoLoteOutbox(0, 0, 0);
        }

        var publicadas = 0;
        var falhas = 0;

        foreach (var mensagem in pendentes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var atividade = BdayFlowDiagnostics.ActivitySource.StartActivity("outbox.publish", ActivityKind.Producer);
            atividade?.SetTag("messaging.system", "rabbitmq");
            atividade?.SetTag("messaging.destination", mensagem.Fila);
            atividade?.SetTag("messaging.message.id", mensagem.Id.ToString());
            atividade?.SetTag("messaging.correlation_id", mensagem.CorrelationId);
            atividade?.SetTag("messaging.message.type", mensagem.Tipo);

            try
            {
                broker.PublicarJson(
                    mensagem.Fila,
                    mensagem.FilaDeadLetter,
                    Encoding.UTF8.GetBytes(mensagem.Payload),
                    mensagem.CorrelationId);

                mensagem.MarcarProcessada(relogio.GetUtcNow().UtcDateTime);
                publicadas++;
                BdayFlowDiagnostics.OutboxPublicadas.Add(1,
                    new KeyValuePair<string, object?>("fila", mensagem.Fila),
                    new KeyValuePair<string, object?>("tipo", mensagem.Tipo));
                logger.LogInformation(
                    "Mensagem outbox {MensagemId} ({Tipo}) publicada na fila {Fila}. CorrelationId={CorrelationId}.",
                    mensagem.Id,
                    mensagem.Tipo,
                    mensagem.Fila,
                    mensagem.CorrelationId);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                falhas++;
                mensagem.RegistrarFalha(ex.Message);
                BdayFlowDiagnostics.OutboxFalhas.Add(1,
                    new KeyValuePair<string, object?>("fila", mensagem.Fila),
                    new KeyValuePair<string, object?>("tipo", mensagem.Tipo));
                atividade?.SetStatus(ActivityStatusCode.Error, ex.Message);
                logger.LogError(
                    ex,
                    "Falha ao publicar mensagem outbox {MensagemId} ({Tipo}) na fila {Fila} (tentativa {Tentativas}). CorrelationId={CorrelationId}.",
                    mensagem.Id,
                    mensagem.Tipo,
                    mensagem.Fila,
                    mensagem.Tentativas,
                    mensagem.CorrelationId);
                break;
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        if (transacao is not null)
            await transacao.CommitAsync(cancellationToken);

        return new ResultadoLoteOutbox(pendentes.Count, publicadas, falhas);
    }
}

public readonly record struct ResultadoLoteOutbox(int Encontradas, int Publicadas, int Falhas);
