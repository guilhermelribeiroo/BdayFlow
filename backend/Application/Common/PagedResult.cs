namespace BdayFlow.Application.Common;

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Pagina,
    int TamanhoPagina,
    int Total);
