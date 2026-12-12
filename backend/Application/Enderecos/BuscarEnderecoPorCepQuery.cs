using BdayFlow.Application.Common;
using FluentValidation;

namespace BdayFlow.Application.Enderecos;

/// <summary>Consulta o endereço correspondente a um CEP, com ou sem máscara.</summary>
public sealed record BuscarEnderecoPorCepQuery(string? Cep);

public sealed class BuscarEnderecoPorCepQueryValidator : AbstractValidator<BuscarEnderecoPorCepQuery>
{
    public BuscarEnderecoPorCepQueryValidator()
    {
        RuleFor(x => x.Cep)
            .Must(CepNormalizacao.EhValido)
            .WithMessage(MensagensDeValidacao.CepInvalido);
    }
}

public static class CepNormalizacao
{
    public static string ExtrairDigitos(string? cep) =>
        string.IsNullOrEmpty(cep)
            ? string.Empty
            : new string(cep.Where(char.IsAsciiDigit).ToArray());

    public static bool EhValido(string? cep) => ExtrairDigitos(cep).Length == 8;
}
