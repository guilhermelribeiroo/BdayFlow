using Microsoft.Extensions.Configuration;
using RabbitMQ.Client;

namespace BdayFlow.Worker.Filas;

internal static class RabbitMqConexoes
{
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
