using BdayFlow.Application.Common;
using BdayFlow.Domain.Enums;
using FluentValidation;

namespace BdayFlow.Application.Notificacoes;

public sealed record ListarNotificacoesQuery(
    DateOnly? Data = null,
    StatusNotificacao? Status = null,
    int Pagina = Paginacao.PaginaPadrao,
    int TamanhoPagina = Paginacao.TamanhoPaginaPadrao);

public sealed class ListarNotificacoesQueryValidator : AbstractValidator<ListarNotificacoesQuery>
{
    public ListarNotificacoesQueryValidator()
    {
        RuleFor(x => x.Pagina)
            .InclusiveBetween(Paginacao.PaginaMinima, Paginacao.PaginaMaxima)
            .WithMessage(MensagensDeValidacao.PaginaForaDoIntervalo);
        RuleFor(x => x.TamanhoPagina)
            .InclusiveBetween(Paginacao.TamanhoPaginaMinimo, Paginacao.TamanhoPaginaMaximo)
            .WithMessage(MensagensDeValidacao.TamanhoPaginaForaDoIntervalo);
        RuleFor(x => x.Status)
            .Must(status => status is null || Enum.IsDefined(status.Value))
            .WithMessage("O status informado é inválido.");
    }
}
