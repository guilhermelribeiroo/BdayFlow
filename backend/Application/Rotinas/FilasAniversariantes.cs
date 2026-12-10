namespace BdayFlow.Application.Rotinas;

public static class FilasAniversariantes
{
    public const string Execucoes = "bdayflow.rotinas.aniversariantes";
    public const string ExecucoesDeadLetter = "bdayflow.rotinas.aniversariantes.dead";
    public const string Emails = "bdayflow.emails.aniversariantes";
    public const string EmailsDeadLetter = "bdayflow.emails.aniversariantes.dead";

    public static string Retry(int tentativa) =>
        $"{Emails}.retry.{tentativa}";
}

public sealed record SolicitarExecucaoAniversariantes(DateOnly DataReferencia);

public sealed record EnviarEmailAniversariante(long UsuarioId, DateOnly DataReferencia);
