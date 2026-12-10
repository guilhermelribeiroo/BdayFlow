namespace BdayFlow.Application.Rotinas;

public interface IExecucaoRotinaPublisher
{
    Task PublicarAsync(DateOnly dataReferencia, CancellationToken cancellationToken = default);
}
