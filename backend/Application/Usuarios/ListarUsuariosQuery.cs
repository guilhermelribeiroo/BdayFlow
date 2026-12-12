using BdayFlow.Application.Common;
using BdayFlow.Domain.Enums;
using FluentValidation;

namespace BdayFlow.Application.Usuarios;

public sealed record ListarUsuariosQuery(
    string? Nome = null,
    string? Email = null,
    Genero? Genero = null,
    int? MesAniversario = null,
    int Pagina = Paginacao.PaginaPadrao,
    int TamanhoPagina = Paginacao.TamanhoPaginaPadrao);

public sealed class ListarUsuariosQueryValidator : AbstractValidator<ListarUsuariosQuery>
{
    public ListarUsuariosQueryValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Pagina)
            .InclusiveBetween(Paginacao.PaginaMinima, Paginacao.PaginaMaxima)
            .WithMessage(MensagensDeValidacao.PaginaForaDoIntervalo);
        RuleFor(x => x.TamanhoPagina)
            .InclusiveBetween(Paginacao.TamanhoPaginaMinimo, Paginacao.TamanhoPaginaMaximo)
            .WithMessage(MensagensDeValidacao.TamanhoPaginaForaDoIntervalo);
        RuleFor(x => x.MesAniversario)
            .Must(mes => mes is null or >= 1 and <= 12)
            .WithMessage("O mês de aniversário deve estar entre 1 e 12.");
        RuleFor(x => x.Genero)
            .Must(genero => genero is null || Enum.IsDefined(genero.Value))
            .WithMessage("O gênero informado é inválido.");
    }
}
