using System.Globalization;
using System.Net.Mail;
using BdayFlow.Infrastructure;
using Microsoft.Extensions.Configuration;

namespace BdayFlow.Worker;

/// <summary>
/// Configuração SMTP tipada e validada na inicialização do Worker. O remetente define também
/// o domínio do Message-ID determinístico, para que a chave de idempotência acompanhe o
/// domínio real configurado em vez de um domínio fixo no código.
/// </summary>
internal sealed record SmtpConfiguracao(
    string Host,
    int Porta,
    string Remetente,
    bool HabilitarSsl,
    string? Usuario,
    string? Senha)
{
    /// <summary>Tempo máximo para o aceite SMTP (configurável por Smtp:TimeoutSegundos).</summary>
    public TimeSpan TimeoutEnvio { get; init; } = TimeSpan.FromSeconds(15);

    public static SmtpConfiguracao Ler(IConfiguration configuration)
    {
        var host = ConfiguracaoObrigatoria.Obter(configuration, "Smtp:Host");
        var remetente = ConfiguracaoObrigatoria.Obter(configuration, "Smtp:Remetente");

        var portaTexto = ConfiguracaoObrigatoria.Obter(configuration, "Smtp:Port");
        if (!int.TryParse(portaTexto, NumberStyles.None, CultureInfo.InvariantCulture, out var porta)
            || porta is < 1 or > 65535)
        {
            throw new InvalidOperationException($"A porta SMTP '{portaTexto}' é inválida.");
        }

        var habilitarSsl = false;
        var sslTexto = configuration["Smtp:EnableSsl"];
        if (!string.IsNullOrWhiteSpace(sslTexto) && !bool.TryParse(sslTexto, out habilitarSsl))
            throw new InvalidOperationException("Smtp:EnableSsl deve ser true ou false.");

        var usuario = configuration["Smtp:Username"]?.Trim();
        var senha = configuration["Smtp:Password"];
        var temUsuario = !string.IsNullOrWhiteSpace(usuario);
        var temSenha = !string.IsNullOrWhiteSpace(senha);
        if (temUsuario != temSenha)
        {
            throw new InvalidOperationException(
                "Smtp:Username e Smtp:Password devem ser informados juntos.");
        }

        try
        {
            _ = new MailAddress(remetente);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException($"O remetente SMTP '{remetente}' é inválido.");
        }

        return new SmtpConfiguracao(
            host,
            porta,
            remetente,
            habilitarSsl,
            temUsuario ? usuario : null,
            temSenha ? senha : null)
        {
            TimeoutEnvio = TimeSpan.FromSeconds(ConfiguracaoOpcional.ObterInteiro(
                configuration, "Smtp:TimeoutSegundos", padrao: 15, minimo: 1, maximo: 600))
        };
    }

    public string DominioDoRemetente => new MailAddress(Remetente).Host;
}
