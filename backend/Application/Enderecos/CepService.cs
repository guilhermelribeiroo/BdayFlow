using BdayFlow.Domain.Exceptions;
using FluentValidation;

namespace BdayFlow.Application.Enderecos;

/// <summary>
/// Consulta CEPs com cache no backend. Somente resultados conclusivos
/// (encontrado ou não encontrado) são cacheados; falhas transitórias não.
/// </summary>
public sealed class CepService(
    IConsultaCepExterna consultaExterna,
    ICacheCep cache,
    IValidator<BuscarEnderecoPorCepQuery> validador)
{
    public async Task<EnderecoPorCepResponse> BuscarAsync(
        BuscarEnderecoPorCepQuery query,
        CancellationToken cancellationToken = default)
    {
        await validador.ValidateAndThrowAsync(query, cancellationToken);

        var digitos = CepNormalizacao.ExtrairDigitos(query.Cep);

        if (cache.TentarObter(digitos, out var entrada))
            return entrada?.Endereco ?? throw NaoEncontradoException.Cep();

        // Null significa CEP inexistente no provedor; indisponibilidade vira exceção.
        var endereco = await consultaExterna.BuscarAsync(digitos, cancellationToken);
        cache.Guardar(digitos, endereco);

        return endereco ?? throw NaoEncontradoException.Cep();
    }
}
