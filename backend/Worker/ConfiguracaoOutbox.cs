using BdayFlow.Infrastructure;
using Microsoft.Extensions.Configuration;

namespace BdayFlow.Worker;

/// <summary>
/// Configuração do relay da outbox, validada na inicialização. Valores inválidos
/// falham em vez de serem corrigidos em silêncio; overrides vazios do compose
/// continuam usando os padrões da aplicação.
/// </summary>
internal sealed record ConfiguracaoOutbox(
    int IntervaloMs,
    int TamanhoLote)
{
    public static ConfiguracaoOutbox Ler(IConfiguration configuration) =>
        new(
            ConfiguracaoOpcional.ObterInteiro(
                configuration, "Outbox:IntervaloMs", padrao: 2000, minimo: 50, maximo: 600_000),
            ConfiguracaoOpcional.ObterInteiro(
                configuration, "Outbox:TamanhoLote", padrao: 50, minimo: 1, maximo: 10_000));
}
