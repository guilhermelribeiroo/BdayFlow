using BdayFlow.Domain.Enums;

namespace BdayFlow.Application.Notificacoes;

public sealed record NotificacaoResponse(
    long Id,
    long UsuarioId,
    string UsuarioNome,
    string Email,
    int Ano,
    DateOnly DataReferencia,
    StatusNotificacao Status,
    int Tentativas,
    DateTime? DataEnvio,
    string? Erro);
