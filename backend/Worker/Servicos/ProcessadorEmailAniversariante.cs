using BdayFlow.Domain.Entities;
using BdayFlow.Domain.Enums;
using BdayFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BdayFlow.Worker.Servicos;

internal sealed class ProcessadorEmailAniversariante(
    ApplicationDbContext dbContext,
    IEnviadorEmailAniversario enviador,
    TimeProvider relogio,
    ConfiguracaoWorker configuracao)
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
            return ResultadoEnvioAniversario.Enviado(notificacao.Tentativas);
        }

        var definitiva = notificacao.Tentativas >= configuracao.MaxTentativas;
        notificacao.RegistrarFalha(falha.Message, definitiva);
        await dbContext.SaveChangesAsync(cancellationToken);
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
