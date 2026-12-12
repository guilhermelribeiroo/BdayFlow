using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using BdayFlow.Application.Rotinas;
using BdayFlow.Domain.Entities;
using BdayFlow.Domain.Enums;
using BdayFlow.Infrastructure.Messaging;
using BdayFlow.Infrastructure.Messaging.Outbox;
using BdayFlow.Worker;
using BdayFlow.Worker.Servicos;
using BdayFlow.Worker.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace BdayFlow.Worker.Tests;

[Collection(WorkerTestCollection.Name)]
public sealed class OutboxTests(WorkerTestEnvironment environment)
{
    [Fact]
    public async Task Falha_no_broker_mantem_mensagem_na_outbox_e_reentrega_quando_recuperar()
    {
        await environment.ResetDatabaseAsync();
        await environment.ResetQueuesAsync();

        var broker = new FlakyBrokerPublisher(falhasAntesDoSucesso: 1);
        using var host = CriarHost(broker);
        var dataReferencia = new DateOnly(2026, 12, 10);

        using (var scope = host.Services.CreateScope())
        {
            var publisher = scope.ServiceProvider.GetRequiredService<IExecucaoRotinaPublisher>();
            await publisher.PublicarAsync(dataReferencia);

            var processador = scope.ServiceProvider.GetRequiredService<ProcessadorOutbox>();
            var primeiraTentativa = await processador.ProcessarLoteAsync(50);

            Assert.Equal(1, primeiraTentativa.Encontradas);
            Assert.Equal(0, primeiraTentativa.Publicadas);
            Assert.Equal(1, primeiraTentativa.Falhas);
        }

        await using (var db = environment.CreateDbContext())
        {
            var pendente = await db.MensagensOutbox.AsNoTracking().SingleAsync();
            Assert.Null(pendente.ProcessadoEm);
            Assert.Equal(1, pendente.Tentativas);
            Assert.Contains("Broker indisponA-vel", pendente.UltimoErro);
            Assert.Empty(broker.Publicadas);
        }

        using (var scope = host.Services.CreateScope())
        {
            var processador = scope.ServiceProvider.GetRequiredService<ProcessadorOutbox>();
            var segundaTentativa = await processador.ProcessarLoteAsync(50);

            Assert.Equal(1, segundaTentativa.Encontradas);
            Assert.Equal(1, segundaTentativa.Publicadas);
            Assert.Equal(0, segundaTentativa.Falhas);
        }

        await using (var db = environment.CreateDbContext())
        {
            var processada = await db.MensagensOutbox.AsNoTracking().SingleAsync();
            Assert.NotNull(processada.ProcessadoEm);
            Assert.Equal(2, processada.Tentativas);
            Assert.Null(processada.UltimoErro);

            var entrega = Assert.Single(broker.Publicadas);
            Assert.Equal(FilasAniversariantes.Execucoes, entrega.Fila);
            var payload = JsonSerializer.Deserialize<SolicitarExecucaoAniversariantes>(
                entrega.Payload,
                SerializacaoMensagem.Padrao);
            Assert.Equal(dataReferencia, payload?.DataReferencia);
        }
    }

    [Fact]
    public async Task Publicacao_em_lote_persiste_todas_as_mensagens_pendentes_na_outbox()
    {
        await environment.ResetDatabaseAsync();
        await environment.ResetQueuesAsync();

        using var host = CriarHost(new FlakyBrokerPublisher(0));
        var dataReferencia = new DateOnly(2026, 5, 20);

        await using (var db = environment.CreateDbContext())
        {
            db.Usuarios.AddRange(
                CriarUsuario("Ana", "ana.outbox@example.test", new DateOnly(1990, 5, 20)),
                CriarUsuario("Bruno", "bruno.outbox@example.test", new DateOnly(1995, 5, 20)),
                CriarUsuario("Carla", "carla.outbox@example.test", new DateOnly(1995, 6, 20)));
            await db.SaveChangesAsync();
        }

        using (var scope = host.Services.CreateScope())
        {
            var processador = scope.ServiceProvider.GetRequiredService<ProcessadorExecucaoAniversariantes>();
            var total = await processador.PublicarAniversariantesAsync(dataReferencia, CancellationToken.None);
            Assert.Equal(2, total);
        }

        await using (var db = environment.CreateDbContext())
        {
            var mensagens = await db.MensagensOutbox
                .AsNoTracking()
                .OrderBy(m => m.CriadoEm)
                .ToListAsync();

            Assert.Equal(2, mensagens.Count);
            Assert.All(mensagens, m =>
            {
                Assert.Equal(FilasAniversariantes.Emails, m.Fila);
                Assert.Equal(FilasAniversariantes.EmailsDeadLetter, m.FilaDeadLetter);
                Assert.Null(m.ProcessadoEm);
            });
        }
    }

    [Fact]
    public async Task Correlation_id_e_persistido_na_outbox_e_propagado_ao_broker()
    {
        await environment.ResetDatabaseAsync();
        await environment.ResetQueuesAsync();

        var broker = new FlakyBrokerPublisher(0);
        using var host = CriarHost(broker);
        var dataReferencia = new DateOnly(2026, 12, 10);
        var correlationId = "corr-test-123";

        using (var scope = host.Services.CreateScope())
        {
            using var escopo = CorrelacaoAtual.AbrirEscopo(correlationId);
            var publisher = scope.ServiceProvider.GetRequiredService<IExecucaoRotinaPublisher>();
            await publisher.PublicarAsync(dataReferencia);

            var processador = scope.ServiceProvider.GetRequiredService<ProcessadorOutbox>();
            await processador.ProcessarLoteAsync(10);
        }

        await using var db = environment.CreateDbContext();
        var mensagem = await db.MensagensOutbox.AsNoTracking().SingleAsync();
        Assert.Equal(correlationId, mensagem.CorrelationId);

        var entrega = Assert.Single(broker.Publicadas);
        Assert.Equal(correlationId, entrega.CorrelationId);
    }

    private IHost CriarHost(IPublicadorBroker broker)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = environment.ConnectionString,
            ["RabbitMq:Host"] = environment.RabbitHost,
            ["RabbitMq:Port"] = environment.RabbitPort.ToString(),
            ["RabbitMq:User"] = "worker-tests",
            ["RabbitMq:Password"] = "worker-tests",
            ["Agendador:ExecutarNaInicializacao"] = "false",
            ["Notificacoes:MaxTentativas"] = "3",
            ["Smtp:Host"] = "localhost",
            ["Smtp:Port"] = "1025",
            ["Smtp:Remetente"] = "parabens@bdayflow.local"
        });
        builder.Services.AddBdayFlowWorker(builder.Configuration, incluirAgendador: false);
        builder.Services.Replace(ServiceDescriptor.Singleton(broker));
        return builder.Build();
    }

    private static Usuario CriarUsuario(string nome, string email, DateOnly nascimento) =>
        Usuario.Criar(
            nome,
            "Outbox",
            email,
            Genero.Outro,
            nascimento,
            new[]
            {
                new DadosEndereco("89010000", "Rua Teste", "10", null, "Centro", "Blumenau", "SC", true)
            },
            TimeProvider.System);

    private sealed class FlakyBrokerPublisher(int falhasAntesDoSucesso) : IPublicadorBroker
    {
        private int _chamadas;
        public ConcurrentQueue<(string Fila, string Payload, string? CorrelationId)> Publicadas { get; } = new();

        public void PublicarJson(string fila, string filaDeadLetter, ReadOnlyMemory<byte> payload, string? correlationId = null)
        {
            var tentativa = Interlocked.Increment(ref _chamadas);
            if (tentativa <= falhasAntesDoSucesso)
                throw new InvalidOperationException("Broker indisponA-vel simulado.");

            Publicadas.Enqueue((fila, Encoding.UTF8.GetString(payload.Span), correlationId));
        }
    }
}
