using BdayFlow.Application.Enderecos;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BdayFlow.Infrastructure.Enderecos;

public static class CepDependencyInjection
{
    /// <summary>
    /// Registra apenas na API: cache local de CEPs e cliente HTTP tipado do ViaCEP.
    /// O `CepService` fica na Application e depende destas abstrações, o que
    /// permite trocar `IMemoryCache` por Redis sem mudar controller ou frontend.
    /// </summary>
    public static IServiceCollection AddConsultaCepBackend(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var configuracao = ConfiguracaoCep.Ler(configuration);

        services.AddMemoryCache(opcoes => opcoes.SizeLimit = configuracao.CacheMaximoEntradas);
        services.AddSingleton(configuracao);
        services.AddSingleton<ICacheCep, CacheMemoriaCep>();
        services.AddHttpClient<IConsultaCepExterna, ViaCepConsultaCep>(cliente =>
        {
            cliente.BaseAddress = configuracao.BaseUrl;
            cliente.Timeout = configuracao.Timeout;
        });

        return services;
    }
}
