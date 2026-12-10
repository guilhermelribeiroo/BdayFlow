using System.Net.Mail;
using BdayFlow.Domain.Common;
using BdayFlow.Domain.Enums;
using BdayFlow.Domain.Exceptions;

namespace BdayFlow.Domain.Entities;

public class Usuario : BaseEntity
{
    public const int IdadeMinima = 16;
    public const int TamanhoMaximoNome = 100;
    public const int TamanhoMaximoEmail = 254;

    private readonly List<Endereco> _enderecos = new();

    public string Nome { get; private set; } = null!;
    public string Sobrenome { get; private set; } = null!;

    /// <summary>E-mail normalizado (sem espaços nas pontas e em minúsculas).</summary>
    public string Email { get; private set; } = null!;

    public Genero Genero { get; private set; }

    public DateOnly DataNascimento { get; private set; }

    public DateTime DataCadastro { get; private set; }
    public DateTime DataAtualizacao { get; private set; }

    public IReadOnlyCollection<Endereco> Enderecos => _enderecos.AsReadOnly();

    protected Usuario() { }

    /// <param name="relogio">
    /// Fonte de tempo. A data de referência para a idade é <c>GetLocalNow()</c>,
    /// então a composição da aplicação define o fuso (America/Sao_Paulo).
    /// </param>
    public static Usuario Criar(
        string nome,
        string sobrenome,
        string email,
        Genero genero,
        DateOnly dataNascimento,
        IEnumerable<DadosEndereco> enderecos,
        TimeProvider relogio)
    {
        ArgumentNullException.ThrowIfNull(enderecos);
        ArgumentNullException.ThrowIfNull(relogio);

        var lista = enderecos.ToList();

        if (lista.Count == 0)
            throw new DomainException("O usuário deve ter ao menos um endereço.");

        if (lista.Count == 1)
            lista[0] = lista[0] with { Principal = true };
        else if (lista.Count(e => e.Principal) != 1)
            throw new DomainException("Informe exatamente um endereço principal.");

        var agora = relogio.GetUtcNow().UtcDateTime;
        var usuario = new Usuario
        {
            DataCadastro = agora,
            DataAtualizacao = agora
        };

        usuario.AplicarDadosPessoais(nome, sobrenome, email, genero, dataNascimento, relogio);

        var novos = lista.Select(dados =>
        {
            var endereco = Endereco.Criar(dados);
            if (dados.Principal)
                endereco.MarcarPrincipal();
            return endereco;
        }).ToList();

        usuario._enderecos.AddRange(novos);
        return usuario;
    }

    /// <summary>Atualiza somente os dados pessoais. Os endereços não são alterados.</summary>
    public void Atualizar(
        string nome,
        string sobrenome,
        string email,
        Genero genero,
        DateOnly dataNascimento,
        TimeProvider relogio)
    {
        ArgumentNullException.ThrowIfNull(relogio);

        AplicarDadosPessoais(nome, sobrenome, email, genero, dataNascimento, relogio);
        DataAtualizacao = relogio.GetUtcNow().UtcDateTime;
    }

    public Endereco AdicionarEndereco(DadosEndereco dados)
    {
        var endereco = Endereco.Criar(dados);

        if (dados.Principal)
        {
            DesmarcarPrincipais();
            endereco.MarcarPrincipal();
        }

        _enderecos.Add(endereco);
        return endereco;
    }

    public void AtualizarEndereco(long enderecoId, DadosEndereco dados)
    {
        ArgumentNullException.ThrowIfNull(dados);

        var endereco = ObterEndereco(enderecoId);

        if (!dados.Principal && endereco.Principal)
            throw new DomainException(
                "Para deixar de ser o principal, marque outro endereço como principal.");

        endereco.Aplicar(dados);

        if (dados.Principal)
            DefinirPrincipal(enderecoId);
    }

    public void DefinirPrincipal(long enderecoId)
    {
        var endereco = ObterEndereco(enderecoId);

        DesmarcarPrincipais();
        endereco.MarcarPrincipal();
    }

    public void RemoverEndereco(long enderecoId)
    {
        var endereco = ObterEndereco(enderecoId);

        if (_enderecos.Count == 1)
            throw new DomainException("Não é permitido remover o único endereço do usuário.");

        if (endereco.Principal)
            throw new DomainException(
                "Marque outro endereço como principal antes de remover o endereço principal.");

        _enderecos.Remove(endereco);
    }

    /// <summary>
    /// Idade completa em <paramref name="hoje"/>. Quem nasceu em 29/02 completa
    /// anos em 28/02 nos anos não bissextos.
    /// </summary>
    public static int CalcularIdade(DateOnly dataNascimento, DateOnly hoje)
    {
        var idade = hoje.Year - dataNascimento.Year;

        if (dataNascimento.AddYears(idade) > hoje)
            idade--;

        return idade;
    }

    private void AplicarDadosPessoais(
        string nome,
        string sobrenome,
        string email,
        Genero genero,
        DateOnly dataNascimento,
        TimeProvider relogio)
    {
        var nomeValido = Guard.Obrigatorio(nome, "O nome", TamanhoMaximoNome);
        var sobrenomeValido = Guard.Obrigatorio(sobrenome, "O sobrenome", TamanhoMaximoNome);
        var emailValido = NormalizarEmail(email);

        if (!Enum.IsDefined(genero))
            throw new DomainException("O gênero informado é inválido.");

        var hoje = DateOnly.FromDateTime(relogio.GetLocalNow().DateTime);

        if (dataNascimento > hoje)
            throw new DomainException("A data de nascimento não pode ser futura.");

        if (CalcularIdade(dataNascimento, hoje) < IdadeMinima)
            throw new DomainException($"O usuário deve ter pelo menos {IdadeMinima} anos.");

        Nome = nomeValido;
        Sobrenome = sobrenomeValido;
        Email = emailValido;
        Genero = genero;
        DataNascimento = dataNascimento;
    }

    /// <summary>
    /// Regra única de e-mail válido, usada pelo domínio e pelos validators da Application
    /// para que ambos aceitem e rejeitem exatamente os mesmos valores.
    /// </summary>
    public static bool EmailEhValido(string? email)
    {
        var texto = email?.Trim();

        return !string.IsNullOrEmpty(texto)
            && texto.Length <= TamanhoMaximoEmail
            && MailAddress.TryCreate(texto, out var endereco)
            && endereco.Address == texto;
    }

    private static string NormalizarEmail(string? email)
    {
        var texto = Guard.Obrigatorio(email, "O e-mail", TamanhoMaximoEmail);

        if (!EmailEhValido(texto))
            throw new DomainException("Informe um e-mail válido.");

        return texto.ToLowerInvariant();
    }

    private Endereco ObterEndereco(long enderecoId) =>
        _enderecos.FirstOrDefault(e => e.Id == enderecoId)
        ?? throw new NaoEncontradoException("Endereço não encontrado.");

    private void DesmarcarPrincipais()
    {
        foreach (var endereco in _enderecos)
            endereco.DesmarcarPrincipal();
    }
}
