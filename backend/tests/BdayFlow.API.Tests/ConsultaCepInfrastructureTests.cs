using System.Net;
using System.Text;
using BdayFlow.Application.Enderecos;
using BdayFlow.Infrastructure.Enderecos;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace BdayFlow.API.Tests;

public sealed class ConsultaCepInfrastructureTests
{
    [Fact]
    public async Task ViaCep_retorna_endereco_encontrado()
    {
        var handler = new FakeHttpMessageHandler(_ => RespostaJson(
            """{"cep":"89010-000","logradouro":"Rua XV de Novembro","bairro":"Centro","localidade":"Blumenau","uf":"sc"}"""));
        var cliente = CriarConsulta(handler);

        var endereco = await cliente.BuscarAsync("89010000");

        Assert.Equal(new EnderecoPorCepResponse("89010000", "Rua XV de Novembro", "Centro", "Blumenau", "SC"), endereco);
        Assert.Equal("https://viacep.com.br/ws/89010000/json/", handler.UltimaUrl);
    }

    [Theory]
    [InlineData("""{"erro":true}""")]
    [InlineData("""{"erro":"true"}""")]
    public async Task ViaCep_retorna_nulo_quando_cep_nao_existe(string corpo)
    {
        var cliente = CriarConsulta(new FakeHttpMessageHandler(_ => RespostaJson(corpo)));

        Assert.Null(await cliente.BuscarAsync("99999999"));
    }

    [Fact]
    public async Task ViaCep_retorna_nulo_para_http_400()
    {
        var cliente = CriarConsulta(new FakeHttpMessageHandler(
            _ => new HttpResponseMessage(HttpStatusCode.BadRequest)));

        Assert.Null(await cliente.BuscarAsync("89010000"));
    }

    [Fact]
    public async Task ViaCep_lanca_indisponivel_para_http_503()
    {
        var cliente = CriarConsulta(new FakeHttpMessageHandler(
            _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));

        await Assert.ThrowsAsync<ConsultaCepIndisponivelException>(
            () => cliente.BuscarAsync("89010000"));
    }

    [Fact]
    public async Task ViaCep_lanca_indisponivel_em_falha_de_rede()
    {
        var cliente = CriarConsulta(new FakeHttpMessageHandler(
            _ => throw new HttpRequestException("falha simulada")));

        await Assert.ThrowsAsync<ConsultaCepIndisponivelException>(
            () => cliente.BuscarAsync("89010000"));
    }

    [Fact]
    public void Cache_memoria_guarda_positivo_e_negativo()
    {
        using var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var cache = new CacheMemoriaCep(memoryCache, ConfiguracaoPadrao());
        var endereco = new EnderecoPorCepResponse("89010000", "Rua XV de Novembro", "Centro", "Blumenau", "SC");

        cache.Guardar("89010000", endereco);
        cache.Guardar("99999999", null);

        Assert.True(cache.TentarObter("89010000", out var positivo));
        Assert.Equal(endereco, positivo!.Endereco);
        Assert.True(cache.TentarObter("99999999", out var negativo));
        Assert.Null(negativo!.Endereco);
        Assert.False(cache.TentarObter("01001000", out _));
    }

    [Fact]
    public void ConfiguracaoCep_usa_padroes_quando_overrides_estao_em_branco()
    {
        var configuracao = ConfiguracaoCep.Ler(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ViaCep:BaseUrl"] = " ",
                ["ViaCep:TimeoutSegundos"] = "",
                ["Cep:CachePositivoMinutos"] = " ",
            })
            .Build());

        Assert.Equal("https://viacep.com.br/ws/", configuracao.BaseUrl.AbsoluteUri);
        Assert.Equal(TimeSpan.FromSeconds(5), configuracao.Timeout);
        Assert.Equal(TimeSpan.FromHours(12), configuracao.CachePositivo);
        Assert.Equal(TimeSpan.FromMinutes(10), configuracao.CacheNegativo);
    }

    private static ViaCepConsultaCep CriarConsulta(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri(ConfiguracaoPadrao().BaseUrl.AbsoluteUri) });

    private static ConfiguracaoCep ConfiguracaoPadrao() =>
        ConfiguracaoCep.Ler(new ConfigurationBuilder().Build());

    private static HttpResponseMessage RespostaJson(string corpo) =>
        new(HttpStatusCode.OK) { Content = new StringContent(corpo, Encoding.UTF8, "application/json") };

    private sealed class FakeHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        : HttpMessageHandler
    {
        public string? UltimaUrl { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            UltimaUrl = request.RequestUri?.AbsoluteUri;
            return Task.FromResult(responder(request));
        }
    }
}
