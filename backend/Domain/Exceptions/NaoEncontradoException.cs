namespace BdayFlow.Domain.Exceptions;

/// <summary>
/// Recurso inexistente. A API converte em 404 (Not Found).
/// </summary>
public class NaoEncontradoException : DomainException
{
    public const string MensagemUsuarioNaoEncontrado = "Usuário não encontrado.";
    public const string MensagemEnderecoNaoEncontrado = "Endereço não encontrado.";
    public const string MensagemCepNaoEncontrado = "CEP não encontrado.";

    public NaoEncontradoException(string message)
        : base(message)
    {
    }

    public static NaoEncontradoException Usuario() => new(MensagemUsuarioNaoEncontrado);

    public static NaoEncontradoException Endereco() => new(MensagemEnderecoNaoEncontrado);

    public static NaoEncontradoException Cep() => new(MensagemCepNaoEncontrado);
}
