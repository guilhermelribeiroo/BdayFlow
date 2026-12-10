namespace BdayFlow.Domain.Common;

public static class UnidadesFederativas
{
    private static readonly HashSet<string> Siglas = new(StringComparer.OrdinalIgnoreCase)
    {
        "AC", "AL", "AP", "AM", "BA", "CE", "DF", "ES", "GO", "MA",
        "MT", "MS", "MG", "PA", "PB", "PR", "PE", "PI", "RJ", "RN",
        "RS", "RO", "RR", "SC", "SP", "SE", "TO"
    };

    public static IReadOnlyCollection<string> Todas => Siglas;

    public static bool EhValida(string? uf) => uf is not null && Siglas.Contains(uf);
}
