using BdayFlow.Domain.Entities;
using System.Globalization;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;

namespace BdayFlow.Worker.Servicos;

internal static partial class MensagemAniversario
{
    private const string TokenNome = "NOME";
    private const string TokenIdade = "IDADE";
    private const string TokenData = "DATA";

    private static readonly string[] TokensObrigatorios = [TokenNome, TokenIdade, TokenData];

    private static readonly Lazy<Template> TemplateTexto = new(() => Template.Carregar("Aniversario.txt"));
    private static readonly Lazy<Template> TemplateHtml = new(() => Template.Carregar("Aniversario.html"));

    public static string MessageId(long usuarioId, int ano, string dominio) =>
        $"<aniversario-{usuarioId}-{ano}@{dominio}>";

    public static int Idade(Usuario usuario, DateOnly dataReferencia) =>
        Usuario.CalcularIdade(usuario.DataNascimento, dataReferencia);

    /// <summary>
    /// Força o carregamento e a validação dos templates na inicialização: arquivo ausente,
    /// token obrigatório faltando ou token desconhecido falham na subida, não no envio.
    /// </summary>
    public static void Validar()
    {
        _ = TemplateTexto.Value;
        _ = TemplateHtml.Value;
    }

    public static string Texto(Usuario usuario, DateOnly dataReferencia)
    {
        var idade = Idade(usuario, dataReferencia);
        var data = dataReferencia.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

        return TemplateTexto.Value.Renderizar(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [TokenNome] = usuario.Nome,
            [TokenIdade] = idade.ToString(CultureInfo.InvariantCulture),
            [TokenData] = data
        });
    }

    public static string Html(Usuario usuario, DateOnly dataReferencia)
    {
        var nome = WebUtility.HtmlEncode(usuario.Nome);
        var idade = Idade(usuario, dataReferencia).ToString(CultureInfo.InvariantCulture);
        var data = WebUtility.HtmlEncode(dataReferencia.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture));

        return TemplateHtml.Value.Renderizar(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [TokenNome] = nome,
            [TokenIdade] = idade,
            [TokenData] = data
        });
    }

    internal static void ValidarTokens(string conteudo, string nomeArquivo)
    {
        var encontrados = TokenRegex().Matches(conteudo)
            .Select(correspondencia => correspondencia.Groups[1].Value)
            .ToHashSet(StringComparer.Ordinal);

        var ausentes = TokensObrigatorios.Where(token => !encontrados.Contains(token)).ToArray();
        if (ausentes.Length > 0)
        {
            throw new InvalidOperationException(
                $"O template '{nomeArquivo}' não contém os tokens obrigatórios: {FormatarTokens(ausentes)}.");
        }

        var desconhecidos = encontrados.Except(TokensObrigatorios, StringComparer.Ordinal).ToArray();
        if (desconhecidos.Length > 0)
        {
            throw new InvalidOperationException(
                $"O template '{nomeArquivo}' contém tokens desconhecidos: {FormatarTokens(desconhecidos)}.");
        }
    }

    private static string FormatarTokens(IEnumerable<string> tokens) =>
        string.Join(", ", tokens.Select(token => $"{{{{{token}}}}}"));

    [GeneratedRegex(@"\{\{\s*([A-Za-z0-9_]+)\s*\}\}", RegexOptions.CultureInvariant)]
    private static partial Regex TokenRegex();

    private sealed class Template
    {
        private readonly string _nomeArquivo;
        private readonly string _conteudo;

        private Template(string nomeArquivo, string conteudo)
        {
            _nomeArquivo = nomeArquivo;
            _conteudo = conteudo;
        }

        public static Template Carregar(string nomeArquivo)
        {
            var assembly = Assembly.GetExecutingAssembly();
            var sufixo = $".Templates.{nomeArquivo}";
            var recursos = assembly.GetManifestResourceNames()
                .Where(nome => nome.EndsWith(sufixo, StringComparison.Ordinal))
                .ToArray();

            if (recursos.Length != 1)
            {
                throw new InvalidOperationException(
                    $"Era esperado exatamente um recurso embutido terminando em '{sufixo}', "
                    + $"mas foram encontrados {recursos.Length}.");
            }

            using var stream = assembly.GetManifestResourceStream(recursos[0])
                ?? throw new InvalidOperationException($"Não foi possível abrir o recurso embutido '{recursos[0]}'.");
            using var reader = new StreamReader(stream);
            var conteudo = reader.ReadToEnd();

            ValidarTokens(conteudo, nomeArquivo);
            return new Template(nomeArquivo, conteudo);
        }

        public string Renderizar(IReadOnlyDictionary<string, string> valores) =>
            TokenRegex().Replace(_conteudo, correspondencia =>
            {
                var token = correspondencia.Groups[1].Value;
                if (valores.TryGetValue(token, out var valor))
                    return valor;

                // Defesa extra: nunca envia um token literal ao usuário.
                throw new InvalidOperationException(
                    $"Token '{correspondencia.Value}' sem valor no template '{_nomeArquivo}'.");
            });
    }
}
