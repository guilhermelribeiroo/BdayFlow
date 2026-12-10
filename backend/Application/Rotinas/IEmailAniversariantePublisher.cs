namespace BdayFlow.Application.Rotinas;

public interface IEmailAniversariantePublisher
{
    Task PublicarAsync(
        long usuarioId,
        DateOnly dataReferencia,
        CancellationToken cancellationToken = default);
}
