using BdayFlow.Application.Rotinas;
using BdayFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BdayFlow.Worker.Servicos;

internal sealed class ProcessadorExecucaoAniversariantes(
    ApplicationDbContext dbContext,
    IEmailAniversariantePublisher publisher)
{
    public async Task<int> PublicarAniversariantesAsync(
        DateOnly dataReferencia,
        CancellationToken cancellationToken)
    {
        var aniversarioDe29Em28 = dataReferencia.Month == 2
            && dataReferencia.Day == 28
            && !DateTime.IsLeapYear(dataReferencia.Year);

        var aniversariantes = await dbContext.Usuarios
            .AsNoTracking()
            .Where(usuario =>
                usuario.DataNascimento.Month == dataReferencia.Month
                && (usuario.DataNascimento.Day == dataReferencia.Day
                    || (aniversarioDe29Em28 && usuario.DataNascimento.Day == 29)))
            .Select(usuario => usuario.Id)
            .ToListAsync(cancellationToken);

        foreach (var usuarioId in aniversariantes)
        {
            await publisher.PublicarAsync(usuarioId, dataReferencia, cancellationToken);
        }

        return aniversariantes.Count;
    }
}
