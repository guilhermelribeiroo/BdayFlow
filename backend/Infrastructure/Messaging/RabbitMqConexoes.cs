using BdayFlow.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace BdayFlow.Infrastructure.Messaging;

/// <summary>
/// Ponto único de criação de conexões RabbitMQ (publisher do relay e consumidores do Worker),
/// declaração de filas duráveis e retry da conexão inicial.
/// </summary>
public static class RabbitMqConexoes
{
    public static ConnectionFactory Criar(IConfiguration configuration)
    {
        var host = ConfiguracaoObrigatoria.Obter(configuration, "RabbitMq:Host");
        var usuario = ConfiguracaoObrigatoria.Obter(configuration, "RabbitMq:User");
        var senha = ConfiguracaoObrigatoria.Obter(configuration, "RabbitMq:Password");
        var portaTexto = configuration["RabbitMq:Port"];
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
            DispatchConsumersAsync = true,
            AutomaticRecoveryEnabled = true,
            NetworkRecoveryInterval = ObterIntervaloReconexao(configuration)
        };
    }

    /// <summary>
    /// Cria a conexão inicial com retry enquanto o broker não está aceitando conexões
    /// (ex.: listener AMQP ainda não subiu). Sem isso, um <see cref="BrokerUnreachableException"/>
    /// na partida derruba o BackgroundService — e o host inteiro — antes de o RabbitMQ ficar pronto.
    /// Falhas de autenticação não são repetidas: indicam configuração errada, não indisponibilidade.
    /// </summary>
    public static async Task<IConnection> CriarConexaoComRetryAsync(
        IConfiguration configuration,
        string fila,
        ILogger logger,
        CancellationToken stoppingToken)
    {
        var intervalo = ObterIntervaloReconexao(configuration);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                return Criar(configuration).CreateConnection();
            }
            catch (Exception ex) when (
                (ex is BrokerUnreachableException && ex is not AuthenticationFailureException)
                || ex is IOException
                || ex is TimeoutException)
            {
                logger.LogWarning(
                    ex,
                    "RabbitMQ indisponível ao iniciar o consumidor da fila {Fila}; nova tentativa em {AtrasoSegundos}s.",
                    fila,
                    intervalo.TotalSeconds);
                await Task.Delay(intervalo, stoppingToken);
            }
        }

        throw new OperationCanceledException(stoppingToken);
    }

    /// <summary>Tempo máximo de espera pelo confirm de uma publicação.</summary>
    public static TimeSpan ObterTimeoutConfirmacao(IConfiguration configuration) =>
        TimeSpan.FromSeconds(ConfiguracaoOpcional.ObterInteiro(
            configuration, "RabbitMq:TimeoutConfirmacaoSegundos", padrao: 5, minimo: 1, maximo: 300));

    /// <summary>Intervalo entre tentativas de reconexão com o broker.</summary>
    public static TimeSpan ObterIntervaloReconexao(IConfiguration configuration) =>
        TimeSpan.FromSeconds(ConfiguracaoOpcional.ObterInteiro(
            configuration, "RabbitMq:IntervaloReconexaoSegundos", padrao: 5, minimo: 1, maximo: 300));

    /// <summary>Declara uma fila durável não exclusiva e não temporária, com os argumentos informados.</summary>
    public static void DeclararFila(
        IModel canal,
        string fila,
        IDictionary<string, object>? arguments = null) =>
        canal.QueueDeclare(
            queue: fila,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: arguments);
}
