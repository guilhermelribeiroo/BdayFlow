using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using BdayFlow.Application.Rotinas;
using BdayFlow.Domain.Entities;
using BdayFlow.Domain.Enums;
using BdayFlow.Infrastructure.Messaging;
using BdayFlow.Infrastructure.Persistence;
using BdayFlow.Worker;
using BdayFlow.Worker.Servicos;
using BdayFlow.Worker.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using Xunit;

namespace BdayFlow.Worker.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class WorkerTestCollection : ICollectionFixture<WorkerTestEnvironment>
{
    public const string Name = "worker-consumers";
}

[Collection(WorkerTestCollection.Name)]
public sealed class WorkerConsumerTests
{
    private static readonly TimeSpan RetryBaseDelay = TimeSpan.FromMilliseconds(40);
    private readonly WorkerTestEnvironment _environment;

    public WorkerConsumerTests(WorkerTestEnvironment environment) =>
        _environment = environment;

    [Fact]
    public void Atraso_das_tentativas_aumenta_exponencialmente()
    {
        var politica = new ExponentialRetryDelayPolicy(TimeSpan.FromSeconds(5));

        Assert.Equal(TimeSpan.FromSeconds(5), politica.GetDelay(1));
        Assert.Equal(TimeSpan.FromSeconds(10), politica.GetDelay(2));
        Assert.Equal(TimeSpan.FromSeconds(20), politica.GetDelay(3));
    }

    [Fact]
    public async Task Falha_transitoria_e_reprocessada_ate_o_email_ser_enviado()
    {
        var remetente = new FakeEmailSender(falhasAntesDoSucesso: 1);
        await using var worker = await IniciarWorkerAsync(remetente);
        var usuarioId = await CriarUsuarioAsync();
        var dataReferencia = DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime);

        await PublicarEmailAsync(worker, usuarioId, dataReferencia);

        var notificacao = await AguardarNotificacaoAsync(
            usuarioId,
            dataReferencia.Year,
            item => item.Status == StatusNotificacao.Enviado);

        Assert.Equal(2, notificacao.Tentativas);
        Assert.Equal(2, remetente.TotalTentativas);
        Assert.Equal(1, remetente.TotalEnvios);
    }

    [Fact]
    public async Task Atingir_limite_de_tentativas_registra_falha_e_manda_mensagem_para_dead_letter()
    {
        var remetente = new FakeEmailSender(falhasAntesDoSucesso: int.MaxValue);
        await using var worker = await IniciarWorkerAsync(remetente);
        var usuarioId = await CriarUsuarioAsync();
        var dataReferencia = DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime);

        await PublicarEmailAsync(worker, usuarioId, dataReferencia);

        var notificacao = await AguardarNotificacaoAsync(
            usuarioId,
            dataReferencia.Year,
            item => item.Status == StatusNotificacao.Falha);
        var corpoDeadLetter = await AguardarMensagemAsync(FilasAniversariantes.EmailsDeadLetter);
        var mensagem = JsonSerializer.Deserialize<EnviarEmailAniversariante>(
            corpoDeadLetter,
            SerializacaoMensagem.Padrao);

        Assert.Equal(3, notificacao.Tentativas);
        Assert.False(string.IsNullOrWhiteSpace(notificacao.Erro));
        Assert.Equal(3, remetente.TotalTentativas);
        Assert.Equal(0, remetente.TotalEnvios);
        Assert.NotNull(mensagem);
        Assert.Equal(usuarioId, mensagem.UsuarioId);
        Assert.Equal(dataReferencia, mensagem.DataReferencia);
    }

    [Fact]
    public async Task Mensagem_invalida_e_movida_para_dead_letter_sem_criar_notificacao()
    {
        await using var worker = await IniciarWorkerAsync(new FakeEmailSender(0));
        var payloadInvalido = Encoding.UTF8.GetBytes("{payload-invalido");

        using (var connection = _environment.CreateRabbitConnection())
        using (var channel = connection.CreateModel())
        {
            channel.BasicPublish(
                exchange: string.Empty,
                routingKey: FilasAniversariantes.Emails,
                mandatory: true,
                basicProperties: channel.CreateBasicProperties(),
                body: payloadInvalido);
        }

        var corpoDeadLetter = await AguardarMensagemAsync(FilasAniversariantes.EmailsDeadLetter);

        Assert.Equal(payloadInvalido, corpoDeadLetter);
    }

    [Fact]
    public async Task Execucao_da_rotina_localiza_nascidos_em_29_de_fevereiro_no_dia_28_de_ano_nao_bissexto()
    {
        var remetente = new FakeEmailSender(0);
        await using var worker = await IniciarWorkerAsync(remetente);
        var usuarioId = await CriarUsuarioAsync(new DateOnly(2000, 2, 29));
        var dataReferencia = new DateOnly(2025, 2, 28);
        using var scope = worker.Host.Services.CreateScope();
        var publisher = scope.ServiceProvider.GetRequiredService<IExecucaoRotinaPublisher>();

        await publisher.PublicarAsync(dataReferencia);

        var notificacao = await AguardarNotificacaoAsync(
            usuarioId,
            dataReferencia.Year,
            item => item.Status == StatusNotificacao.Enviado);

        Assert.Equal(dataReferencia, notificacao.DataReferencia);
        Assert.Equal(1, notificacao.Tentativas);
        Assert.Equal(1, remetente.TotalEnvios);
        var enviado = Assert.Single(remetente.Envios);
        Assert.Equal(usuarioId, enviado.UsuarioId);
        Assert.Contains("25 anos", enviado.Html);
        Assert.Contains("25 anos", enviado.Texto);
    }

    [Fact]
    public async Task Duas_execucoes_da_rotina_no_mesmo_dia_geram_um_unico_envio()
    {
        var remetente = new FakeEmailSender(0);
        await using var worker = await IniciarWorkerAsync(remetente);
        var dataReferencia = DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime);
        var usuarioId = await CriarUsuarioAsync(dataReferencia.AddYears(-30));
        using var scope = worker.Host.Services.CreateScope();
        var publisher = scope.ServiceProvider.GetRequiredService<IExecucaoRotinaPublisher>();

        await publisher.PublicarAsync(dataReferencia);
        await AguardarNotificacaoAsync(
            usuarioId,
            dataReferencia.Year,
            item => item.Status == StatusNotificacao.Enviado);

        await publisher.PublicarAsync(dataReferencia);
        await Task.Delay(TimeSpan.FromMilliseconds(300));

        await using var db = _environment.CreateDbContext();
        var notificacoes = await db.Notificacoes
            .AsNoTracking()
            .Where(item => item.UsuarioId == usuarioId && item.Ano == dataReferencia.Year)
            .ToListAsync();

        Assert.Single(notificacoes);
        Assert.Equal(1, remetente.TotalEnvios);
        Assert.Equal(1, notificacoes[0].Tentativas);
    }

    [Fact]
    public async Task Repetir_mensagem_de_usuario_ja_enviado_nao_envia_novamente()
    {
        var remetente = new FakeEmailSender(0);
        await using var worker = await IniciarWorkerAsync(remetente);
        var usuarioId = await CriarUsuarioAsync();
        var dataReferencia = DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime);

        await PublicarEmailAsync(worker, usuarioId, dataReferencia);
        var notificacao = await AguardarNotificacaoAsync(
            usuarioId,
            dataReferencia.Year,
            item => item.Status == StatusNotificacao.Enviado);

        await PublicarEmailAsync(worker, usuarioId, dataReferencia);
        await Task.Delay(TimeSpan.FromMilliseconds(250));

        var persistida = await ObterNotificacaoAsync(usuarioId, dataReferencia.Year);
        Assert.Equal(1, remetente.TotalEnvios);
        Assert.NotNull(persistida);
        Assert.Equal(notificacao.Tentativas, persistida.Tentativas);
    }

    private async Task<WorkerTestRun> IniciarWorkerAsync(FakeEmailSender remetente)
    {
        await _environment.ResetDatabaseAsync();
        await _environment.ResetQueuesAsync();

        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = _environment.ConnectionString,
            ["RabbitMq:Host"] = _environment.RabbitHost,
            ["RabbitMq:Port"] = _environment.RabbitPort.ToString(),
            ["RabbitMq:User"] = "worker-tests",
            ["RabbitMq:Password"] = "worker-tests",
            ["Agendador:Horario"] = "23:59",
            ["FusoHorario:Id"] = "America/Sao_Paulo",
            ["Agendador:ExecutarNaInicializacao"] = "false",
            ["Notificacoes:MaxTentativas"] = "3",
            ["Outbox:IntervaloMs"] = "50",
            ["Smtp:Host"] = "localhost",
            ["Smtp:Port"] = "1025",
            ["Smtp:Remetente"] = "parabens@bdayflow.local"
        });
        builder.Services.AddBdayFlowWorker(builder.Configuration, incluirAgendador: false);
        builder.Services.Replace(ServiceDescriptor.Singleton<IRetryDelayPolicy>(
            new ExponentialRetryDelayPolicy(RetryBaseDelay)));
        builder.Services.RemoveAll<IEnviadorEmailAniversario>();
        builder.Services.AddSingleton<IEnviadorEmailAniversario>(remetente);

        var host = builder.Build();
        await host.StartAsync();
        _environment.MarkTopologyCreated();
        return new WorkerTestRun(host);
    }

    private async Task<long> CriarUsuarioAsync(DateOnly? nascimento = null)
    {
        var hoje = DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime);
        var usuario = Usuario.Criar(
            "Teste",
            "Worker",
            $"worker.{Guid.NewGuid():N}@example.test",
            Genero.Feminino,
            nascimento ?? hoje.AddYears(-30),
            new[]
            {
                new DadosEndereco(
                    "89010000",
                    "Rua de Teste",
                    "1",
                    null,
                    "Centro",
                    "Blumenau",
                    "SC",
                    true)
            },
            TimeProvider.System);

        await using var db = _environment.CreateDbContext();
        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync();
        return usuario.Id;
    }

    private static async Task PublicarEmailAsync(
        WorkerTestRun worker,
        long usuarioId,
        DateOnly dataReferencia)
    {
        using var scope = worker.Host.Services.CreateScope();
        var publisher = scope.ServiceProvider.GetRequiredService<IEmailAniversariantePublisher>();
        await publisher.PublicarAsync(usuarioId, dataReferencia);
    }

    private async Task<NotificacaoAniversario> AguardarNotificacaoAsync(
        long usuarioId,
        int ano,
        Func<NotificacaoAniversario, bool> condicao)
    {
        var limite = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < limite)
        {
            var notificacao = await ObterNotificacaoAsync(usuarioId, ano);
            if (notificacao is not null && condicao(notificacao))
                return notificacao;

            await Task.Delay(TimeSpan.FromMilliseconds(25));
        }

        throw new TimeoutException(
            $"A notificação do usuário {usuarioId} no ano {ano} não atingiu o estado esperado.");
    }

    private async Task<NotificacaoAniversario?> ObterNotificacaoAsync(long usuarioId, int ano)
    {
        await using var db = _environment.CreateDbContext();
        return await db.Notificacoes
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.UsuarioId == usuarioId && item.Ano == ano);
    }

    private async Task<byte[]> AguardarMensagemAsync(string fila)
    {
        using var connection = _environment.CreateRabbitConnection();
        using var channel = connection.CreateModel();
        var limite = DateTime.UtcNow.AddSeconds(15);

        while (DateTime.UtcNow < limite)
        {
            var mensagem = channel.BasicGet(fila, autoAck: true);
            if (mensagem is not null)
                return mensagem.Body.ToArray();

            await Task.Delay(TimeSpan.FromMilliseconds(25));
        }

        throw new TimeoutException($"Nenhuma mensagem chegou à fila '{fila}'.");
    }

    private sealed class WorkerTestRun(IHost host) : IAsyncDisposable
    {
        public IHost Host { get; } = host;

        public async ValueTask DisposeAsync()
        {
            await Host.StopAsync();
            Host.Dispose();
        }
    }

    private sealed class FakeEmailSender(int falhasAntesDoSucesso) : IEnviadorEmailAniversario
    {
        private readonly ConcurrentQueue<(long UsuarioId, string Html, string Texto)> _envios = new();
        private int _totalTentativas;

        public int TotalTentativas => Volatile.Read(ref _totalTentativas);
        public int TotalEnvios => _envios.Count;
        public IEnumerable<(long UsuarioId, string Html, string Texto)> Envios => _envios;

        public Task EnviarAsync(
            Usuario usuario,
            DateOnly dataReferencia,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var tentativa = Interlocked.Increment(ref _totalTentativas);
            if (tentativa <= falhasAntesDoSucesso)
                throw new InvalidOperationException("Falha SMTP simulada.");

            _envios.Enqueue((
                usuario.Id,
                MensagemAniversario.Html(usuario, dataReferencia),
                MensagemAniversario.Texto(usuario, dataReferencia)));
            return Task.CompletedTask;
        }
    }
}
