namespace BdayFlow.Application.Enderecos;

/// <summary>Falha transitória ao consultar o provedor externo de CEPs.</summary>
public sealed class ConsultaCepIndisponivelException : Exception
{
    public const string Mensagem =
        "O serviço de consulta de CEP está indisponível no momento. Tente novamente em instantes.";

    public ConsultaCepIndisponivelException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
