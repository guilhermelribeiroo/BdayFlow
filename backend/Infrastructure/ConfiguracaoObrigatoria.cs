using Microsoft.Extensions.Configuration;

namespace BdayFlow.Infrastructure;

/// <summary>Lê uma configuração obrigatória, falhando na inicialização quando ausente/em branco.</summary>
public static class ConfiguracaoObrigatoria
{
    public static string Obter(IConfiguration configuration, string chave)
    {
        var valor = configuration[chave];
        if (string.IsNullOrWhiteSpace(valor))
            throw new InvalidOperationException($"A configuração '{chave}' não foi informada.");

        return valor;
    }
}
