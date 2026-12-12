using BdayFlow.Domain.Entities;
using System.Globalization;
using System.Net;
using System.Reflection;

namespace BdayFlow.Worker.Servicos;

internal static class MensagemAniversario
{
    private static readonly Lazy<string> TemplateTexto = new(() => CarregarTemplate("Aniversario.txt"));
    private static readonly Lazy<string> TemplateHtml = new(() => CarregarTemplate("Aniversario.html"));

    public static string MessageId(long usuarioId, int ano, string dominio) =>
        $"<aniversario-{usuarioId}-{ano}@{dominio}>";

    public static int Idade(Usuario usuario, DateOnly dataReferencia) =>
        Usuario.CalcularIdade(usuario.DataNascimento, dataReferencia);

    public static string Texto(Usuario usuario, DateOnly dataReferencia)
    {
        var idade = Idade(usuario, dataReferencia);
        var data = dataReferencia.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

        return TemplateTexto.Value
            .Replace("{{NOME}}", usuario.Nome, StringComparison.Ordinal)
            .Replace("{{IDADE}}", idade.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("{{DATA}}", data, StringComparison.Ordinal);
    }

    public static string Html(Usuario usuario, DateOnly dataReferencia)
    {
        var nome = WebUtility.HtmlEncode(usuario.Nome);
        var idade = Idade(usuario, dataReferencia).ToString(CultureInfo.InvariantCulture);
        var data = WebUtility.HtmlEncode(dataReferencia.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture));

        return TemplateHtml.Value
            .Replace("{{NOME}}", nome, StringComparison.Ordinal)
            .Replace("{{IDADE}}", idade, StringComparison.Ordinal)
            .Replace("{{DATA}}", data, StringComparison.Ordinal);
    }

    private static string CarregarTemplate(string nomeArquivo)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var recurso = assembly.GetManifestResourceNames()
            .Single(nome => nome.EndsWith($".Templates.{nomeArquivo}", StringComparison.Ordinal));

        using var stream = assembly.GetManifestResourceStream(recurso)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
