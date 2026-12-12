namespace BdayFlow.Application.Enderecos;

/// <summary>
/// Resultado em cache. `Endereco` nulo representa o resultado negativo
/// conhecido (CEP inexistente), distinguido da ausência de entrada no cache.
/// </summary>
public sealed record EntradaCacheCep(EnderecoPorCepResponse? Endereco);

/// <summary>Cache das consultas de CEP, para não repetir chamadas ao provedor externo.</summary>
public interface ICacheCep
{
    bool TentarObter(string digitos, out EntradaCacheCep? entrada);

    void Guardar(string digitos, EnderecoPorCepResponse? endereco);
}
