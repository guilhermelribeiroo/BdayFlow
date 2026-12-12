using BdayFlow.Application.Rotinas;
using BdayFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using Xunit;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

namespace BdayFlow.Worker.Tests.Support;

public sealed class WorkerTestEnvironment : IAsyncLifetime
{
    private const string RabbitUser = "worker-tests";
    private const string RabbitPassword = "worker-tests";
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16.16-alpine")
        .Build();
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:3.13.7-management-alpine")
        .WithUsername(RabbitUser)
        .WithPassword(RabbitPassword)
        .Build();
    private readonly IContainer _mailpit = new ContainerBuilder("axllent/mailpit:v1.35")
        .WithPortBinding(1025, true)
        .WithPortBinding(8025, true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(8025).ForPath("/api/v1/messages")))
        .Build();
    private bool _topologyCreated;

    public string ConnectionString => _postgres.GetConnectionString();
    public string RabbitHost => _rabbit.Hostname;
    public int RabbitPort => _rabbit.GetMappedPublicPort(5672);
    public string MailpitHost => _mailpit.Hostname;
    public int MailpitSmtpPort => _mailpit.GetMappedPublicPort(1025);
    public string MailpitBaseUrl => $"http://{_mailpit.Hostname}:{_mailpit.GetMappedPublicPort(8025)}";

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbit.StartAsync(), _mailpit.StartAsync());

        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await Task.WhenAll(
            _rabbit.DisposeAsync().AsTask(),
            _postgres.DisposeAsync().AsTask(),
            _mailpit.DisposeAsync().AsTask());
    }

    public async Task ResetDatabaseAsync()
    {
        await using var db = CreateDbContext();

        // Deriva as tabelas do modelo EF para que uma entidade nova não vaze
        // estado entre testes por esquecimento na lista de TRUNCATE.
        var tabelas = db.Model.GetEntityTypes()
            .Select(entidade => entidade.GetTableName())
            .Where(nome => !string.IsNullOrWhiteSpace(nome))
            .Distinct(StringComparer.Ordinal)
            .Select(nome => $"\"{nome}\"");

        await db.Database.ExecuteSqlRawAsync(
            $"TRUNCATE TABLE {string.Join(", ", tabelas)} RESTART IDENTITY CASCADE;");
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

    public async Task ResetMailpitAsync()
    {
        using var http = new HttpClient { BaseAddress = new Uri(MailpitBaseUrl) };
        using var response = await http.DeleteAsync("/api/v1/messages");
        response.EnsureSuccessStatusCode();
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
