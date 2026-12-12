using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace BdayFlow.Worker.Servicos;

internal interface IConfirmacaoEntregaEmail
{
    Task<bool> JaEntregueAsync(string messageId, CancellationToken cancellationToken);
}

internal sealed class MailpitConfirmacaoEntregaEmail(
    HttpClient httpClient,
    IConfiguration configuration,
    ILogger<MailpitConfirmacaoEntregaEmail> logger) : IConfirmacaoEntregaEmail
{
    public async Task<bool> JaEntregueAsync(string messageId, CancellationToken cancellationToken)
    {
        var baseUrl = configuration["Mailpit:BaseUrl"];
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            logger.LogWarning(
                "Mailpit:BaseUrl não configurada: a confirmação de entrega está desabilitada " +
                "e o envio degrada para at-least-once (reenvio possível) para evitar perda.");
            return false;
        }

        try
        {
            // Mailpit armazena o Message-ID sem os colchetes angulares no índice.
            var normalized = messageId.Trim().Trim('<', '>');
            var uri = new Uri(new Uri(baseUrl.TrimEnd('/') + "/"), 
                $"api/v1/search?query=Message-ID:\"{Uri.EscapeDataString(normalized)}\"");

            using var response = await httpClient.GetAsync(uri, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "Consulta ao Mailpit retornou {StatusCode} ao confirmar Message-ID {MessageId}.",
                    (int)response.StatusCode,
                    messageId);
                return false;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            if (json.RootElement.TryGetProperty("messages_count", out var count))
                return count.GetInt32() > 0;

            if (json.RootElement.TryGetProperty("messages", out var messages)
                && messages.ValueKind == JsonValueKind.Array)
            {
                return messages.GetArrayLength() > 0;
            }

            return false;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex,
                "Não foi possível confirmar no Mailpit a entrega do Message-ID {MessageId}.",
                messageId);
            return false;
        }
    }
}
