namespace BdayFlow.Application.Abstractions;

/// <summary>
/// Confirma as alterações pendentes. A implementação traduz violações de unicidade do banco
/// em <see cref="Domain.Exceptions.ConflitoException"/>.
/// </summary>
public interface IUnitOfWork
{
    Task SalvarAsync(CancellationToken cancellationToken = default);
}
