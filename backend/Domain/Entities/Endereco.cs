using BdayFlow.Domain.Common;
using BdayFlow.Domain.Exceptions;

namespace BdayFlow.Domain.Entities;

public class Endereco : BaseEntity
{
    public const int TamanhoCep = 8;
    public const int TamanhoMaximoLogradouro = 150;
    public const int TamanhoMaximoNumero = 10;
    public const int TamanhoMaximoComplemento = 100;
    public const int TamanhoMaximoBairro = 100;
    public const int TamanhoMaximoCidade = 100;

    public const string MensagemCepInvalido =
        "O CEP deve conter exatamente 8 dígitos, sem máscara.";

    public long UsuarioId { get; private set; }

    public string Cep { get; private set; } = null!;
    public string Logradouro { get; private set; } = null!;
    public string Numero { get; private set; } = null!;
    public string? Complemento { get; private set; }
    public string Bairro { get; private set; } = null!;
    public string Cidade { get; private set; } = null!;
    public string Uf { get; private set; } = null!;

    public bool Principal { get; private set; }

    public Usuario Usuario { get; private set; } = null!;

    protected Endereco() { }

    internal static Endereco Criar(DadosEndereco dados)
    {
        var endereco = new Endereco();
        endereco.Aplicar(dados);
        return endereco;
    }

    /// <summary>
    /// Valida e aplica os dados. Nada é alterado se algum campo for inválido.
    /// O campo <see cref="DadosEndereco.Principal"/> é controlado pelo <see cref="Usuario"/>.
    /// </summary>
    internal void Aplicar(DadosEndereco dados)
    {
        ArgumentNullException.ThrowIfNull(dados);

        var cep = dados.Cep?.Trim() ?? string.Empty;
        if (cep.Length != TamanhoCep || !Guard.SomenteDigitos(cep))
            throw new DomainException(MensagemCepInvalido);

        var logradouro = Guard.Obrigatorio(dados.Logradouro, "O logradouro", TamanhoMaximoLogradouro);

        var numero = Guard.Obrigatorio(dados.Numero, "O número", TamanhoMaximoNumero);
        if (!Guard.SomenteDigitos(numero))
            throw new DomainException("O número deve conter somente dígitos.");

        var complemento = Guard.Opcional(dados.Complemento, "O complemento", TamanhoMaximoComplemento);
        var bairro = Guard.Obrigatorio(dados.Bairro, "O bairro", TamanhoMaximoBairro);
        var cidade = Guard.Obrigatorio(dados.Cidade, "A cidade", TamanhoMaximoCidade);

        var uf = dados.Uf?.Trim() ?? string.Empty;
        if (!UnidadesFederativas.EhValida(uf))
            throw new DomainException("Informe uma UF válida.");

        Cep = cep;
        Logradouro = logradouro;
        Numero = numero;
        Complemento = complemento;
        Bairro = bairro;
        Cidade = cidade;
        Uf = uf.ToUpperInvariant();
    }

    internal void MarcarPrincipal() => Principal = true;

    internal void DesmarcarPrincipal() => Principal = false;
}
