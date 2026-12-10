using BdayFlow.Domain.Enums;
using FluentValidation;

namespace BdayFlow.Application.Notificacoes;

public sealed record ListarNotificacoesQuery(
    DateOnly? Data = null,
    StatusNotificacao? Status = null,
    int Pagina = 1,
    int TamanhoPagina = 10);

public sealed class ListarNotificacoesQueryValidator : AbstractValidator<ListarNotificacoesQuery>
{
    public ListarNotificacoesQueryValidator()
    {
        RuleFor(x => x.Pagina)
            .InclusiveBetween(1, 1_000_000).WithMessage("A página deve estar entre 1 e 1.000.000.");
        RuleFor(x => x.TamanhoPagina)
            .InclusiveBetween(1, 100).WithMessage("O tamanho da página deve estar entre 1 e 100.");
        RuleFor(x => x.Status)
            .Must(status => status is null || Enum.IsDefined(status.Value))
            .WithMessage("O status informado é inválido.");
    }
}
