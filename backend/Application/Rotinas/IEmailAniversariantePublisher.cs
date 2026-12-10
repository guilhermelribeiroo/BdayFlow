namespace BdayFlow.Application.Rotinas;

public interface IEmailAniversariantePublisher
{
    Task PublicarAsync(
        long usuarioId,
        DateOnly dataReferencia,
        CancellationToken cancellationToken = default);

    Task PublicarLoteAsync(
        IEnumerable<long> usuariosIds,
        DateOnly dataReferencia,
        CancellationToken cancellationToken = default);
}
