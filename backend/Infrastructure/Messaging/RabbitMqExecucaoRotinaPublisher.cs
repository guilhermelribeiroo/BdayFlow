using System.Text.Json;
using BdayFlow.Application.Rotinas;
using Microsoft.Extensions.Configuration;
using RabbitMQ.Client;

namespace BdayFlow.Infrastructure.Messaging;

internal sealed class RabbitMqExecucaoRotinaPublisher :
    IExecucaoRotinaPublisher,
    IEmailAniversariantePublisher,
    IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IConfiguration _configuration;
    private readonly object _sincronizacao = new();
    private IConnection? _conexao;

    public RabbitMqExecucaoRotinaPublisher(IConfiguration configuration) =>
        _configuration = configuration;

    public Task PublicarAsync(
        DateOnly dataReferencia,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Publicar(
            FilasAniversariantes.Execucoes,
            FilasAniversariantes.ExecucoesDeadLetter,
            new SolicitarExecucaoAniversariantes(dataReferencia));

        return Task.CompletedTask;
    }

    public Task PublicarAsync(
        long usuarioId,
        DateOnly dataReferencia,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Publicar(
            FilasAniversariantes.Emails,
            FilasAniversariantes.EmailsDeadLetter,
            new EnviarEmailAniversariante(usuarioId, dataReferencia));

        return Task.CompletedTask;
    }

    private void Publicar(string fila, string filaDeFalha, object mensagem)
    {
        using var canal = ObterConexao().CreateModel();
        canal.QueueDeclare(
            filaDeFalha,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);

        canal.QueueDeclare(
            queue: fila,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);
        canal.ConfirmSelect();

        var corpo = JsonSerializer.SerializeToUtf8Bytes(mensagem, JsonOptions);
        var propriedades = canal.CreateBasicProperties();
        propriedades.Persistent = true;
        propriedades.ContentType = "application/json";

        canal.BasicPublish(
            exchange: string.Empty,
            routingKey: fila,
            mandatory: true,
            basicProperties: propriedades,
            body: corpo);
        canal.WaitForConfirmsOrDie(TimeSpan.FromSeconds(5));
    }

    public void Dispose()
    {
        lock (_sincronizacao)
        {
            _conexao?.Dispose();
            _conexao = null;
        }
    }

    private IConnection ObterConexao()
    {
        lock (_sincronizacao)
        {
            return _conexao ??= CriarFactory().CreateConnection();
        }
    }

    private ConnectionFactory CriarFactory()
    {
        var host = ObterObrigatorio("RabbitMq:Host");
        var usuario = ObterObrigatorio("RabbitMq:User");
        var senha = ObterObrigatorio("RabbitMq:Password");
        var portaTexto = _configuration["RabbitMq:Port"];
        var porta = 5672;

        if (!string.IsNullOrWhiteSpace(portaTexto)
            && (!int.TryParse(portaTexto, out porta) || porta is < 1 or > 65535))
        {
            throw new InvalidOperationException($"A porta do RabbitMQ '{portaTexto}' é inválida.");
        }

        return new ConnectionFactory
        {
            HostName = host,
            Port = porta,
            UserName = usuario,
            Password = senha,
            AutomaticRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(5)
        };
    }

    private string ObterObrigatorio(string chave)
    {
        var valor = _configuration[chave];
        if (string.IsNullOrWhiteSpace(valor))
            throw new InvalidOperationException($"A configuração '{chave}' do RabbitMQ não foi informada.");

        return valor;
    }
}
