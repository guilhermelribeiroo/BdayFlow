using BdayFlow.Infrastructure.Messaging.Outbox;
using Microsoft.Extensions.Configuration;
using RabbitMQ.Client;

namespace BdayFlow.Infrastructure.Messaging;

internal sealed class RabbitMqBrokerPublisher :
    IPublicadorBroker,
    IDisposable
{
    private readonly IConfiguration _configuration;
    private readonly object _sincronizacao = new();
    private IConnection? _conexao;

    public RabbitMqBrokerPublisher(IConfiguration configuration) =>
        _configuration = configuration;

    public void PublicarJson(string fila, string filaDeadLetter, ReadOnlyMemory<byte> payload, string? correlationId = null)
    {
        using var canal = ObterConexao().CreateModel();
        canal.QueueDeclare(
            filaDeadLetter,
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

        var propriedades = canal.CreateBasicProperties();
        propriedades.Persistent = true;
        propriedades.ContentType = "application/json";
        if (!string.IsNullOrWhiteSpace(correlationId))
        {
            propriedades.CorrelationId = correlationId;
            propriedades.Headers ??= new Dictionary<string, object>();
            propriedades.Headers["x-correlation-id"] = correlationId;
        }

        canal.BasicPublish(
            exchange: string.Empty,
            routingKey: fila,
            mandatory: true,
            basicProperties: propriedades,
            body: payload);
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
            if (_conexao is { IsOpen: true })
                return _conexao;

            _conexao?.Dispose();
            _conexao = CriarFactory().CreateConnection();
            return _conexao;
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
