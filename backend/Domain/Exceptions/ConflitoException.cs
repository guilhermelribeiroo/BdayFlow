namespace BdayFlow.Domain.Exceptions;

/// <summary>
/// Conflito com o estado atual (por exemplo, e-mail já cadastrado).
/// A API converte em 409 (Conflict).
/// </summary>
public class ConflitoException : DomainException
{
    public string? Campo { get; }

    public ConflitoException(string message, string? campo = null) : base(message) =>
        Campo = campo;

    public static ConflitoException EmailJaCadastrado() =>
        new("Já existe um usuário cadastrado com este e-mail.", "email");
}
