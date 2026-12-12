namespace BdayFlow.Application.Common;

/// <summary>
/// Limites de paginação compartilhados pelas queries e validators. O frontend
/// replica apenas os defaults visuais (constantes.ts); os limites de contrato
/// vivem aqui, no mesmo lugar em que são validados.
/// </summary>
public static class Paginacao
{
    public const int PaginaMinima = 1;
    public const int PaginaMaxima = 1_000_000;
    public const int TamanhoPaginaMinimo = 1;
    public const int TamanhoPaginaMaximo = 100;
    public const int PaginaPadrao = PaginaMinima;
    public const int TamanhoPaginaPadrao = 10;
}
