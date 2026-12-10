namespace BdayFlow.Domain.Exceptions;

/// <summary>
/// Recurso inexistente. A API converte em 404 (Not Found).
/// </summary>
public class NaoEncontradoException : DomainException
{
    public NaoEncontradoException(string message)
        : base(message)
    {
    }
}
