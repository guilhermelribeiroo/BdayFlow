namespace BdayFlow.Domain.Exceptions;

/// <summary>
/// Representa uma violação de uma regra de negócio do domínio.
/// </summary>
public class DomainException : Exception
{
    public DomainException(string message)
        : base(message)
    {
    }

    public DomainException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
