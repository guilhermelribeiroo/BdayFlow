using System.Text.Json;

namespace BdayFlow.Infrastructure.Messaging;

/// <summary>
/// Opções JSON únicas das mensagens (serialização no publisher/outbox e desserialização
/// nos consumidores precisam usar exatamente as mesmas regras — web defaults/camelCase).
/// </summary>
public static class SerializacaoMensagem
{
    public static readonly JsonSerializerOptions Padrao = new(JsonSerializerDefaults.Web);
}
