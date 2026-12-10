using BdayFlow.Application.Enderecos;
using BdayFlow.Domain.Entities;
using FluentValidation;

namespace BdayFlow.Application.Usuarios;

public sealed class CriarUsuarioValidator : AbstractValidator<CriarUsuarioRequest>
{
    private readonly TimeProvider _relogio;

    public CriarUsuarioValidator(TimeProvider relogio)
    {
        _relogio = relogio;

        // Em cada campo, só a primeira falha é reportada.
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Nome)
            .NotEmpty().WithMessage("O nome é obrigatório.")
            .MaximumLength(Usuario.TamanhoMaximoNome)
            .WithMessage($"O nome deve ter no máximo {Usuario.TamanhoMaximoNome} caracteres.");

        RuleFor(x => x.Sobrenome)
            .NotEmpty().WithMessage("O sobrenome é obrigatório.")
            .MaximumLength(Usuario.TamanhoMaximoNome)
            .WithMessage($"O sobrenome deve ter no máximo {Usuario.TamanhoMaximoNome} caracteres.");

        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("O e-mail é obrigatório.")
            .MaximumLength(Usuario.TamanhoMaximoEmail)
            .WithMessage($"O e-mail deve ter no máximo {Usuario.TamanhoMaximoEmail} caracteres.")
            .Must(Usuario.EmailEhValido).WithMessage("Informe um e-mail válido.");

        RuleFor(x => x.Genero)
            .NotNull().WithMessage("O gênero é obrigatório.")
            .IsInEnum().WithMessage("O gênero informado é inválido.");

        RuleFor(x => x.DataNascimento)
            .NotNull().WithMessage("A data de nascimento é obrigatória.")
            .Must(data => data!.Value <= Hoje())
            .WithMessage("A data de nascimento não pode ser futura.")
            .Must(data => Usuario.CalcularIdade(data!.Value, Hoje()) >= Usuario.IdadeMinima)
            .WithMessage($"O usuário deve ter pelo menos {Usuario.IdadeMinima} anos.");

        RuleFor(x => x.Enderecos)
            .NotEmpty().WithMessage("Informe ao menos um endereço.")
            .Must(TemExatamenteUmPrincipal).WithMessage("Informe exatamente um endereço principal.");

        // Itens nulos da lista são erro; o validador do endereço não roda para eles.
        RuleForEach(x => x.Enderecos)
            .NotNull().WithMessage("O endereço não pode ser nulo.")
            .SetValidator(new CriarEnderecoValidator()!);
    }

    private DateOnly Hoje() => DateOnly.FromDateTime(_relogio.GetLocalNow().DateTime);

    // Com um único endereço ele é o principal, mesmo sem a marcação.
    private static bool TemExatamenteUmPrincipal(IReadOnlyList<CriarEnderecoRequest?>? enderecos) =>
        enderecos is { Count: 1 } || enderecos?.Count(e => e is { Principal: true }) == 1;
}
