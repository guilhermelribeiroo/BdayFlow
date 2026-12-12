namespace BdayFlow.Application.Enderecos;

/// <summary>
/// Fonte externa de CEPs. Retorna `null` quando o CEP não existe e lança
/// <see cref="ConsultaCepIndisponivelException"/> em falhas transitórias.
/// </summary>
public interface IConsultaCepExterna
{
    Task<EnderecoPorCepResponse?> BuscarAsync(string digitos, CancellationToken cancellationToken = default);
}
