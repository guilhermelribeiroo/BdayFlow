using BdayFlow.Domain.Enums;
using BdayFlow.Domain.Exceptions;

namespace BdayFlow.Domain.Entities;

public class NotificacaoAniversario : BaseEntity
{
    public long UsuarioId { get; private set; }

    public int Ano { get; private set; }
    public DateOnly DataReferencia { get; private set; }

    public StatusNotificacao Status { get; private set; }
    public int Tentativas { get; private set; }
    public DateTime? DataEnvio { get; private set; }
    public string? Erro { get; private set; }

    public Usuario Usuario { get; private set; } = null!;
    protected NotificacaoAniversario() { }

    public static NotificacaoAniversario Criar(long usuarioId, DateOnly dataReferencia) =>
        new()
        {
            UsuarioId = usuarioId,
            Ano = dataReferencia.Year,
            DataReferencia = dataReferencia,
            Status = StatusNotificacao.Pendente
        };

    public void IniciarTentativa()
    {
        if (Status == StatusNotificacao.Enviado)
            throw new DomainException("A notificação já foi enviada.");

        Tentativas = checked(Tentativas + 1);
        Status = StatusNotificacao.Pendente;
        DataEnvio = null;
        Erro = null;
    }

    public void MarcarEnviada(DateTime dataEnvioUtc)
    {
        if (Tentativas == 0)
            throw new DomainException("A notificação precisa ter ao menos uma tentativa.");

        Status = StatusNotificacao.Enviado;
        DataEnvio = DateTime.SpecifyKind(dataEnvioUtc, DateTimeKind.Utc);
        Erro = null;
    }

    public void RegistrarFalha(string erro, bool definitiva)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(erro);
        Status = definitiva ? StatusNotificacao.Falha : StatusNotificacao.Pendente;
        Erro = erro.Length <= 2000 ? erro : erro[..2000];
    }
}
