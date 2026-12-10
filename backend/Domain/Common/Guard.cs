using BdayFlow.Domain.Exceptions;

namespace BdayFlow.Domain.Common;

internal static class Guard
{
    /// <summary>Texto obrigatório: aplica Trim e valida tamanho máximo.</summary>
    public static string Obrigatorio(string? valor, string campo, int tamanhoMaximo)
    {
        var texto = valor?.Trim();

        if (string.IsNullOrEmpty(texto))
            throw new DomainException($"{campo} é obrigatório.");

        if (texto.Length > tamanhoMaximo)
            throw new DomainException($"{campo} deve ter no máximo {tamanhoMaximo} caracteres.");

        return texto;
    }

    /// <summary>Texto opcional: aplica Trim, devolve null quando vazio e valida tamanho máximo.</summary>
    public static string? Opcional(string? valor, string campo, int tamanhoMaximo)
    {
        var texto = valor?.Trim();

        if (string.IsNullOrEmpty(texto))
            return null;

        if (texto.Length > tamanhoMaximo)
            throw new DomainException($"{campo} deve ter no máximo {tamanhoMaximo} caracteres.");

        return texto;
    }

    public static bool SomenteDigitos(string texto) => texto.All(char.IsAsciiDigit);
}
