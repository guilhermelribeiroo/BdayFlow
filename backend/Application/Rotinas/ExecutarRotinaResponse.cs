namespace BdayFlow.Application.Rotinas;

/// <summary>Resposta (202) ao enfileirar a rotina de aniversariantes.</summary>
public sealed record ExecutarRotinaResponse(DateOnly DataReferencia);
