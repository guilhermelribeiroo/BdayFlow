using BdayFlow.Domain.Entities;
using BdayFlow.Domain.Enums;
using BdayFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BdayFlow.Worker.Servicos;

internal sealed class ProcessadorEmailAniversariante(
    ApplicationDbContext dbContext,
    IEnviadorEmailAniversario enviador,
    IConfirmacaoEntregaEmail confirmacaoEntrega,
    TimeProvider relogio,
    ConfiguracaoWorker configuracao,
    SmtpConfiguracao smtpConfiguracao,
    ILogger<ProcessadorEmailAniversariante> logger)
{
    public async Task<ResultadoEnvioAniversario> ProcessarAsync(
        long usuarioId,
        DateOnly dataReferencia,
        CancellationToken cancellationToken)
    {
        var usuario = await dbContext.Usuarios
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == usuarioId, cancellationToken);

        if (usuario is null)
            return ResultadoEnvioAniversario.UsuarioRemovido;

        var notificacao = await dbContext.Notificacoes
            .FirstOrDefaultAsync(
                item => item.UsuarioId == usuarioId && item.Ano == dataReferencia.Year,
                cancellationToken);

        if (notificacao?.Status == StatusNotificacao.Enviado)
            return ResultadoEnvioAniversario.JaEnviado;

        // Garantia efetiva (sem provedor com idempotency key): a tentativa é persistida como
        // Pendente antes do SMTP. Se o processo cair após o SMTP aceitar mas antes de confirmar
        // no banco (ou em timeout ambíguo), a mensagem será reentregue. Consultamos o Mailpit pelo
        // Message-ID determinístico (usuario+ano = chave de negócio). Se já foi aceita, confirmamos
        // o envio no banco sem reenviar.
        var messageId = MensagemAniversario.MessageId(
            usuarioId,
            dataReferencia.Year,
            smtpConfiguracao.DominioDoRemetente);
        if (notificacao is { Status: StatusNotificacao.Pendente, Tentativas: > 0 }
            && await confirmacaoEntrega.JaEntregueAsync(messageId, cancellationToken))
        {
            notificacao.MarcarEnviada(relogio.GetUtcNow().UtcDateTime);
            await dbContext.SaveChangesAsync(cancellationToken);
            logger.LogInformation(
                "Envio do usuário {UsuarioId} ({Ano}) confirmado no Mailpit pelo Message-ID {MessageId}; reenvio evitado.",
                usuarioId,
                dataReferencia.Year,
                messageId);
            return ResultadoEnvioAniversario.Enviado(notificacao.Tentativas);
        }

        if (notificacao is null)
        {
            notificacao = NotificacaoAniversario.Criar(usuarioId, dataReferencia);
            dbContext.Notificacoes.Add(notificacao);
        }

        if (notificacao.Tentativas >= configuracao.MaxTentativas)
        {
            if (notificacao.Status != StatusNotificacao.Falha)
            {
                notificacao.RegistrarFalha(
                    "O limite máximo de tentativas foi atingido.",
                    definitiva: true);
                await dbContext.SaveChangesAsync(cancellationToken);
            }

            return ResultadoEnvioAniversario.TentativasEsgotadas(notificacao.Tentativas);
        }

        notificacao.IniciarTentativa();
        await dbContext.SaveChangesAsync(cancellationToken);

        Exception? falha = null;
        try
        {
            await enviador.EnviarAsync(usuario, dataReferencia, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            falha = ex;
        }

        if (falha is null)
        {
            notificacao.MarcarEnviada(relogio.GetUtcNow().UtcDateTime);
            await dbContext.SaveChangesAsync(cancellationToken);
            logger.LogInformation("E-mail de aniversário enviado para UsuarioId={UsuarioId} Ano={Ano} Tentativas={Tentativas}.",
                usuarioId, dataReferencia.Year, notificacao.Tentativas);
            return ResultadoEnvioAniversario.Enviado(notificacao.Tentativas);
        }

        // Falha/timeout ambíguo: o SMTP pode ter aceitado antes do erro. Confirmamos no Mailpit
        // pelo Message-ID determinístico para evitar duplicata na próxima tentativa.
        if (await confirmacaoEntrega.JaEntregueAsync(messageId, cancellationToken))
        {
            notificacao.MarcarEnviada(relogio.GetUtcNow().UtcDateTime);
            await dbContext.SaveChangesAsync(cancellationToken);
            logger.LogWarning(
                falha,
                "SMTP falhou de forma ambígua, mas o Message-ID {MessageId} já existe no Mailpit; envio confirmado sem reenvio. UsuarioId={UsuarioId} Ano={Ano}.",
                messageId,
                usuarioId,
                dataReferencia.Year);
            return ResultadoEnvioAniversario.Enviado(notificacao.Tentativas);
        }

        var definitiva = notificacao.Tentativas >= configuracao.MaxTentativas;
        notificacao.RegistrarFalha(falha.Message, definitiva);
        await dbContext.SaveChangesAsync(cancellationToken);
        logger.LogWarning(falha,
            "Falha ao enviar e-mail. UsuarioId={UsuarioId} Ano={Ano} Tentativa={Tentativa} Definitiva={Definitiva}.",
            usuarioId, dataReferencia.Year, notificacao.Tentativas, definitiva);
        return definitiva
            ? ResultadoEnvioAniversario.TentativasEsgotadas(notificacao.Tentativas)
            : ResultadoEnvioAniversario.FalhaTemporaria(notificacao.Tentativas);
    }
}

internal sealed record ResultadoEnvioAniversario(
    bool Concluido,
    bool Definitivo,
    int Tentativas)
{
    public static ResultadoEnvioAniversario UsuarioRemovido { get; } = new(true, true, 0);
    public static ResultadoEnvioAniversario JaEnviado { get; } = new(true, true, 0);
    public static ResultadoEnvioAniversario Enviado(int tentativas) => new(true, true, tentativas);
    public static ResultadoEnvioAniversario FalhaTemporaria(int tentativas) =>
        new(false, false, tentativas);
    public static ResultadoEnvioAniversario TentativasEsgotadas(int tentativas) =>
        new(false, true, tentativas);
}
