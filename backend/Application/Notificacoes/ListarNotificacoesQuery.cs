using BdayFlow.Application.Common;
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
            .InclusiveBetween(1, 1_000_000).WithMessage(MensagensDeValidacao.PaginaForaDoIntervalo);
        RuleFor(x => x.TamanhoPagina)
            .InclusiveBetween(1, 100).WithMessage(MensagensDeValidacao.TamanhoPaginaForaDoIntervalo);
        RuleFor(x => x.Status)
            .Must(status => status is null || Enum.IsDefined(status.Value))
            .WithMessage("O status informado é inválido.");
    }
}
