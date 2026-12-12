using BdayFlow.Application.Enderecos;
using BdayFlow.Domain.Exceptions;
using FluentValidation;
using Xunit;

namespace BdayFlow.Application.Tests;

public sealed class CepServiceTests
{
    [Fact]
    public async Task Busca_encontrada_usa_cache_e_evita_nova_consulta_externa()
    {
        var externa = new ConsultaExternaFalsa
        {
            Resultado = new EnderecoPorCepResponse("89010000", "Rua XV de Novembro", "Centro", "Blumenau", "SC")
        };
        var cache = new CacheFalso();
        var service = CriarService(externa, cache);

        var primeira = await service.BuscarAsync(new BuscarEnderecoPorCepQuery("89010-000"));
        var segunda = await service.BuscarAsync(new BuscarEnderecoPorCepQuery("89010000"));

        Assert.Equal("Blumenau", primeira.Cidade);
        Assert.Equal(primeira, segunda);
        Assert.Equal(1, externa.Chamadas);
        Assert.Equal("89010000", externa.UltimoCep);
    }

    [Fact]
    public async Task Cep_inexistente_e_cacheado_negativamente()
    {
        var externa = new ConsultaExternaFalsa { Resultado = null };
        var cache = new CacheFalso();
        var service = CriarService(externa, cache);

        await Assert.ThrowsAsync<NaoEncontradoException>(
            () => service.BuscarAsync(new BuscarEnderecoPorCepQuery("99999999")));
        await Assert.ThrowsAsync<NaoEncontradoException>(
            () => service.BuscarAsync(new BuscarEnderecoPorCepQuery("99999-999")));

        Assert.Equal(1, externa.Chamadas);
        Assert.True(cache.TentarObter("99999999", out var entrada));
        Assert.Null(entrada!.Endereco);
    }

    [Fact]
    public async Task Falha_transitoria_nao_e_cacheada()
    {
        var externa = new ConsultaExternaFalsa
        {
            Erro = new ConsultaCepIndisponivelException(ConsultaCepIndisponivelException.Mensagem)
        };
        var cache = new CacheFalso();
        var service = CriarService(externa, cache);

        await Assert.ThrowsAsync<ConsultaCepIndisponivelException>(
            () => service.BuscarAsync(new BuscarEnderecoPorCepQuery("89010000")));
        await Assert.ThrowsAsync<ConsultaCepIndisponivelException>(
            () => service.BuscarAsync(new BuscarEnderecoPorCepQuery("89010000")));

        Assert.Equal(2, externa.Chamadas);
        Assert.False(cache.TentarObter("89010000", out _));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("8901")]
    [InlineData("890100000")]
    public async Task Cep_invalido_falha_na_validacao_sem_consultar_externa(string? cep)
    {
        var externa = new ConsultaExternaFalsa();
        var service = CriarService(externa, new CacheFalso());

        await Assert.ThrowsAsync<ValidationException>(
            () => service.BuscarAsync(new BuscarEnderecoPorCepQuery(cep)));

        Assert.Equal(0, externa.Chamadas);
    }

    private static CepService CriarService(IConsultaCepExterna externa, ICacheCep cache) =>
        new(externa, cache, new BuscarEnderecoPorCepQueryValidator());

    private sealed class ConsultaExternaFalsa : IConsultaCepExterna
    {
        public EnderecoPorCepResponse? Resultado { get; init; }
        public ConsultaCepIndisponivelException? Erro { get; init; }
        public int Chamadas { get; private set; }
        public string? UltimoCep { get; private set; }

        public Task<EnderecoPorCepResponse?> BuscarAsync(
            string digitos,
            CancellationToken cancellationToken = default)
        {
            Chamadas++;
            UltimoCep = digitos;
            if (Erro is not null)
                throw Erro;
            return Task.FromResult(Resultado);
        }
    }

    private sealed class CacheFalso : ICacheCep
    {
        private readonly Dictionary<string, EntradaCacheCep> _entradas = new(StringComparer.Ordinal);

        public bool TentarObter(string digitos, out EntradaCacheCep? entrada) =>
            _entradas.TryGetValue(digitos, out entrada);

        public void Guardar(string digitos, EnderecoPorCepResponse? endereco) =>
            _entradas[digitos] = new EntradaCacheCep(endereco);
    }
}
