using BdayFlow.Domain.Entities;

namespace BdayFlow.Worker.Servicos;

internal interface IEnviadorEmailAniversario
{
    Task EnviarAsync(
        Usuario usuario,
        DateOnly dataReferencia,
        CancellationToken cancellationToken);
}
