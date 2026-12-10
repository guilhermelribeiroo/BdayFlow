using System.Globalization;
using System.Net;
using System.Net.Mail;
using System.Text;
using BdayFlow.Domain.Entities;
using Microsoft.Extensions.Configuration;

namespace BdayFlow.Worker.Servicos;

internal sealed class EnviadorEmailSmtp(IConfiguration configuration) : IEnviadorEmailAniversario
{
    public async Task EnviarAsync(
        Usuario usuario,
        DateOnly dataReferencia,
        CancellationToken cancellationToken)
    {
        var host = ObterObrigatorio("Smtp:Host");
        var portText = ObterObrigatorio("Smtp:Port");
        var remetente = ObterObrigatorio("Smtp:Remetente");

        if (!int.TryParse(portText, out var port) || port is < 1 or > 65535)
            throw new InvalidOperationException($"A porta SMTP '{portText}' é inválida.");

        using var mensagem = new MailMessage
        {
            From = new MailAddress(remetente),
            Subject = $"Feliz aniversário, {usuario.Nome}!",
            SubjectEncoding = Encoding.UTF8,
            BodyEncoding = Encoding.UTF8,
            AlternateViews =
            {
                AlternateView.CreateAlternateViewFromString(
                    MensagemAniversario.Texto(usuario, dataReferencia),
                    Encoding.UTF8,
                    "text/plain"),
                AlternateView.CreateAlternateViewFromString(
                    MensagemAniversario.Html(usuario, dataReferencia),
                    Encoding.UTF8,
                    "text/html")
            }
        };
        mensagem.To.Add(new MailAddress(usuario.Email));
        mensagem.Headers["Message-ID"] = MensagemAniversario.MessageId(usuario.Id, dataReferencia.Year);

        using var cliente = new SmtpClient(host, port)
        {
            EnableSsl = false,
            DeliveryMethod = SmtpDeliveryMethod.Network
        };

        cancellationToken.ThrowIfCancellationRequested();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        await cliente.SendMailAsync(mensagem, timeout.Token);
    }

    private string ObterObrigatorio(string chave)
    {
        var valor = configuration[chave];
        if (string.IsNullOrWhiteSpace(valor))
            throw new InvalidOperationException(
                $"A configuração '{chave}' é obrigatória para o envio de e-mail.");
        return valor;
    }
}
