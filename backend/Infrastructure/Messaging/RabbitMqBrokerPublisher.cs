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
        RabbitMqConexoes.DeclararFila(canal, filaDeadLetter);
        RabbitMqConexoes.DeclararFila(canal, fila);
        canal.ConfirmSelect();

        var propriedades = canal.CreateBasicProperties();
        propriedades.Persistent = true;
        propriedades.ContentType = CabecalhosMensagem.ContentTypeJson;
        CabecalhosMensagem.AplicarCorrelationId(propriedades, correlationId);

        canal.BasicPublish(
            exchange: string.Empty,
            routingKey: fila,
            mandatory: true,
            basicProperties: propriedades,
            body: payload);
        canal.WaitForConfirmsOrDie(RabbitMqConexoes.ObterTimeoutConfirmacao(_configuration));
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
            _conexao = RabbitMqConexoes.Criar(_configuration).CreateConnection();
            return _conexao;
        }
    }
}
