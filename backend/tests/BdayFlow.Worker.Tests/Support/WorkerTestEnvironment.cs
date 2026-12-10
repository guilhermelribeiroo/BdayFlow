using BdayFlow.Application.Rotinas;
using BdayFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using Xunit;

namespace BdayFlow.Worker.Tests.Support;

public sealed class WorkerTestEnvironment : IAsyncLifetime
{
    private const string RabbitUser = "worker-tests";
    private const string RabbitPassword = "worker-tests";
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine")
        .Build();
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:3-management")
        .WithUsername(RabbitUser)
        .WithPassword(RabbitPassword)
        .Build();
    private bool _topologyCreated;

    public string ConnectionString => _postgres.GetConnectionString();
    public string RabbitHost => _rabbit.Hostname;
    public int RabbitPort => _rabbit.GetMappedPublicPort(5672);

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbit.StartAsync());

        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await _rabbit.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    public async Task ResetDatabaseAsync()
    {
        await using var db = CreateDbContext();
        await db.Database.ExecuteSqlRawAsync(
            "TRUNCATE TABLE mensagens_outbox, notificacoes_aniversario, enderecos, usuarios RESTART IDENTITY CASCADE;");
    }

    public async Task ResetQueuesAsync()
    {
        if (!_topologyCreated)
            return;

        using var connection = CreateRabbitConnection();
        using var channel = connection.CreateModel();
        foreach (var queue in Queues())
            channel.QueuePurge(queue);
    }

    public void MarkTopologyCreated() => _topologyCreated = true;

    public ApplicationDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;
        return new ApplicationDbContext(options);
    }

    public IConnection CreateRabbitConnection() =>
        new ConnectionFactory
        {
            HostName = RabbitHost,
            Port = RabbitPort,
            UserName = RabbitUser,
            Password = RabbitPassword,
            DispatchConsumersAsync = true
        }.CreateConnection();

    private static IEnumerable<string> Queues()
    {
        yield return FilasAniversariantes.Execucoes;
        yield return FilasAniversariantes.ExecucoesDeadLetter;
        yield return FilasAniversariantes.Emails;
        yield return FilasAniversariantes.EmailsDeadLetter;
        yield return FilasAniversariantes.Retry(1);
        yield return FilasAniversariantes.Retry(2);
    }
}
