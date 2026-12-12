using Microsoft.Extensions.Configuration;

namespace BdayFlow.Infrastructure.Enderecos;

/// <summary>
/// Configuração da consulta externa de CEP e do cache em memória, validada
/// na inicialização. Overrides vazios do compose usam os padrões da aplicação.
/// </summary>
public sealed record ConfiguracaoCep(
    Uri BaseUrl,
    TimeSpan Timeout,
    TimeSpan CachePositivo,
    TimeSpan CacheNegativo,
    long CacheMaximoEntradas)
{
    public const string BaseUrlPadrao = "https://viacep.com.br/ws";

    public static ConfiguracaoCep Ler(IConfiguration configuration)
    {
        var baseUrlTexto = ObterTexto(configuration, "ViaCep:BaseUrl", BaseUrlPadrao);
        if (!Uri.TryCreate(baseUrlTexto, UriKind.Absolute, out var baseUrl)
            || baseUrl.Scheme is not ("http" or "https"))
        {
            throw new InvalidOperationException(
                "A configuração 'ViaCep:BaseUrl' deve ser uma URL HTTP ou HTTPS válida.");
        }

        if (!baseUrl.AbsoluteUri.EndsWith('/'))
            baseUrl = new Uri(baseUrl.AbsoluteUri + "/");

        return new ConfiguracaoCep(
            baseUrl,
            TimeSpan.FromSeconds(ConfiguracaoOpcional.ObterInteiro(
                configuration, "ViaCep:TimeoutSegundos", padrao: 5, minimo: 1, maximo: 30)),
            TimeSpan.FromMinutes(ConfiguracaoOpcional.ObterInteiro(
                configuration, "Cep:CachePositivoMinutos", padrao: 720, minimo: 1, maximo: 10_080)),
            TimeSpan.FromMinutes(ConfiguracaoOpcional.ObterInteiro(
                configuration, "Cep:CacheNegativoMinutos", padrao: 10, minimo: 1, maximo: 1_440)),
            ConfiguracaoOpcional.ObterInteiro(
                configuration, "Cep:CacheMaximoEntradas", padrao: 10_000, minimo: 100, maximo: 1_000_000));
    }

    private static string ObterTexto(IConfiguration configuration, string chave, string padrao)
    {
        var valor = configuration[chave];
        return string.IsNullOrWhiteSpace(valor) ? padrao : valor.Trim();
    }
}
