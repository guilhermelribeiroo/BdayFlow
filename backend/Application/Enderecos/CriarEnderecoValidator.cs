using BdayFlow.Domain.Common;
using BdayFlow.Domain.Entities;
using FluentValidation;

namespace BdayFlow.Application.Enderecos;

public sealed class CriarEnderecoValidator : AbstractValidator<CriarEnderecoRequest>
{
    public CriarEnderecoValidator()
    {
        // Em cada campo, só a primeira falha é reportada.
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Cep)
            .NotEmpty().WithMessage("O CEP é obrigatório.")
            .Matches("^[0-9]{8}$").WithMessage("O CEP deve conter exatamente 8 dígitos, sem máscara.");

        RuleFor(x => x.Logradouro)
            .NotEmpty().WithMessage("O logradouro é obrigatório.")
            .MaximumLength(Endereco.TamanhoMaximoLogradouro)
            .WithMessage($"O logradouro deve ter no máximo {Endereco.TamanhoMaximoLogradouro} caracteres.");

        RuleFor(x => x.Numero)
            .NotEmpty().WithMessage("O número é obrigatório.")
            .Matches("^[0-9]+$").WithMessage("O número deve conter somente dígitos.")
            .MaximumLength(Endereco.TamanhoMaximoNumero)
            .WithMessage($"O número deve ter no máximo {Endereco.TamanhoMaximoNumero} dígitos.");

        RuleFor(x => x.Complemento)
            .MaximumLength(Endereco.TamanhoMaximoComplemento)
            .WithMessage($"O complemento deve ter no máximo {Endereco.TamanhoMaximoComplemento} caracteres.");

        RuleFor(x => x.Bairro)
            .NotEmpty().WithMessage("O bairro é obrigatório.")
            .MaximumLength(Endereco.TamanhoMaximoBairro)
            .WithMessage($"O bairro deve ter no máximo {Endereco.TamanhoMaximoBairro} caracteres.");

        RuleFor(x => x.Cidade)
            .NotEmpty().WithMessage("A cidade é obrigatória.")
            .MaximumLength(Endereco.TamanhoMaximoCidade)
            .WithMessage($"A cidade deve ter no máximo {Endereco.TamanhoMaximoCidade} caracteres.");

        RuleFor(x => x.Uf)
            .NotEmpty().WithMessage("A UF é obrigatória.")
            .Must(UnidadesFederativas.EhValida).WithMessage("Informe uma UF válida (ex.: SC).");
    }
}
