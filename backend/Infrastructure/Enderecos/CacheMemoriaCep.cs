using BdayFlow.Application.Enderecos;
using Microsoft.Extensions.Caching.Memory;

namespace BdayFlow.Infrastructure.Enderecos;

/// <summary>
/// Cache local de CEPs em `IMemoryCache`. Resultados encontrados e não
/// encontrados têm TTLs distintos; o chamador não cacheia falhas transitórias.
/// </summary>
public sealed class CacheMemoriaCep(
    IMemoryCache cache,
    ConfiguracaoCep configuracao) : ICacheCep
{
    public bool TentarObter(string digitos, out EntradaCacheCep? entrada) =>
        cache.TryGetValue(Chave(digitos), out entrada);

    public void Guardar(string digitos, EnderecoPorCepResponse? endereco)
    {
        var opcoes = new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = endereco is null
                ? configuracao.CacheNegativo
                : configuracao.CachePositivo,
            Size = 1
        };

        cache.Set(Chave(digitos), new EntradaCacheCep(endereco), opcoes);
    }

    private static string Chave(string digitos) => $"cep:{digitos}";
}
