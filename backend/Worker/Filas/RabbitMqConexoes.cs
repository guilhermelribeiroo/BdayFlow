using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace BdayFlow.Worker.Filas;

internal static class RabbitMqConexoes
{
    private static readonly TimeSpan IntervaloEntreTentativas = TimeSpan.FromSeconds(5);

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
                    IntervaloEntreTentativas.TotalSeconds);
                await Task.Delay(IntervaloEntreTentativas, stoppingToken);
            }
        }

        throw new OperationCanceledException(stoppingToken);
    }


    public static ConnectionFactory Criar(IConfiguration configuration)
    {
        var host = ObterObrigatorio(configuration, "RabbitMq:Host");
        var usuario = ObterObrigatorio(configuration, "RabbitMq:User");
        var senha = ObterObrigatorio(configuration, "RabbitMq:Password");
        var portaTexto = configuration["RabbitMq:Port"] ?? "5672";

        if (!int.TryParse(portaTexto, out var porta) || porta is < 1 or > 65535)
            throw new InvalidOperationException($"A porta do RabbitMQ '{portaTexto}' é inválida.");

        return new ConnectionFactory
        {
            HostName = host,
            Port = porta,
            UserName = usuario,
            Password = senha,
            DispatchConsumersAsync = true,
            AutomaticRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(5)
        };
    }

    private static string ObterObrigatorio(IConfiguration configuration, string chave)
    {
        var valor = configuration[chave];
        if (string.IsNullOrWhiteSpace(valor))
            throw new InvalidOperationException($"A configuração '{chave}' do RabbitMQ não foi informada.");

        return valor;
    }
}
