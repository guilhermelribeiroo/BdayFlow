using System.Globalization;
using Microsoft.Extensions.Configuration;

namespace BdayFlow.Infrastructure;

/// <summary>
/// Lê uma configuração opcional com validação de faixa, mantendo a mesma regra
/// para overrides vazios do compose (usa o padrão) e valores inválidos (falha na
/// inicialização em vez de corrigir em silêncio).
/// </summary>
public static class ConfiguracaoOpcional
{
    public static int ObterInteiro(
        IConfiguration configuration,
        string chave,
        int padrao,
        int minimo,
        int maximo)
    {
        var texto = configuration[chave];
        if (string.IsNullOrWhiteSpace(texto))
            return padrao;

        if (!int.TryParse(texto.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var valor)
            || valor < minimo
            || valor > maximo)
        {
            throw new InvalidOperationException(
                $"A configuração '{chave}' deve ser um inteiro entre {minimo} e {maximo}.");
        }

        return valor;
    }
}
