using System.Net;
using System.Net.Mail;
using System.Text;
using BdayFlow.Domain.Entities;

namespace BdayFlow.Worker.Servicos;

internal sealed class EnviadorEmailSmtp(SmtpConfiguracao smtp) : IEnviadorEmailAniversario
{
    public async Task EnviarAsync(
        Usuario usuario,
        DateOnly dataReferencia,
        CancellationToken cancellationToken)
    {
        using var mensagem = new MailMessage
        {
            From = new MailAddress(smtp.Remetente),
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
        mensagem.Headers["Message-ID"] =
            MensagemAniversario.MessageId(usuario.Id, dataReferencia.Year, smtp.DominioDoRemetente);

        using var cliente = new SmtpClient(smtp.Host, smtp.Porta)
        {
            // EnableSsl usa STARTTLS na porta informada. O SmtpClient não suporta TLS
            // implícito (porta 465); nesse caso use uma porta STARTTLS (ex.: 587).
            EnableSsl = smtp.HabilitarSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network
        };

        if (smtp.Usuario is { } usuarioSmtp)
            cliente.Credentials = new NetworkCredential(usuarioSmtp, smtp.Senha);

        cancellationToken.ThrowIfCancellationRequested();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        await cliente.SendMailAsync(mensagem, timeout.Token);
    }
}
