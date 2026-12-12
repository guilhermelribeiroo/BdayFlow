using System.Text.Json;
using BdayFlow.Domain.Entities;
using BdayFlow.Domain.Enums;
using BdayFlow.Infrastructure.Persistence;
using BdayFlow.Worker.Servicos;
using BdayFlow.Worker.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BdayFlow.Worker.Tests;

[Collection(WorkerTestCollection.Name)]
public sealed class GarantiaEfetivaEnvioEmailTests(WorkerTestEnvironment environment)
{
    private const string DominioRemetente = "bdayflow.local";

    [Fact]
    public async Task Reentrega_apos_queda_antes_de_confirmar_no_banco_confirma_sem_reenviar()
    {
        await environment.ResetDatabaseAsync();
        await environment.ResetMailpitAsync();

        var dataReferencia = new DateOnly(2026, 12, 10);
        var usuario = await CriarUsuarioAsync(dataReferencia);
        var messageId = MensagemAniversario.MessageId(usuario.Id, dataReferencia.Year, DominioRemetente);
        await InserirMensagemNoMailpitAsync(usuario, dataReferencia);

        // Simula queda: SMTP já aceitou (mensagem no Mailpit) e tentativa ficou pendente no banco.
        await using (var db = environment.CreateDbContext())
        {
            var notificacao = NotificacaoAniversario.Criar(usuario.Id, dataReferencia);
            notificacao.IniciarTentativa();
            db.Notificacoes.Add(notificacao);
            await db.SaveChangesAsync();
        }

        var enviador = new ContadorEnvio();
        var processador = CriarProcessador(enviador);

        var resultado = await processador.ProcessarAsync(usuario.Id, dataReferencia, CancellationToken.None);

        Assert.True(resultado.Concluido);
        Assert.Equal(0, enviador.Chamadas);

        await using var verificacao = environment.CreateDbContext();
        var persistida = await verificacao.Notificacoes.AsNoTracking().SingleAsync();
        Assert.Equal(StatusNotificacao.Enviado, persistida.Status);
        Assert.Equal(1, persistida.Tentativas);

        var totalNoMailpit = await ContarMensagensPorMessageIdAsync(messageId);
        Assert.Equal(1, totalNoMailpit);
    }

    [Fact]
    public async Task Falha_ambigua_do_smtp_com_message_id_ja_aceito_confirma_sem_duplicar()
    {
        await environment.ResetDatabaseAsync();
        await environment.ResetMailpitAsync();

        var dataReferencia = new DateOnly(2026, 12, 10);
        var usuario = await CriarUsuarioAsync(dataReferencia);
        var messageId = MensagemAniversario.MessageId(usuario.Id, dataReferencia.Year, DominioRemetente);

        // Simula aceite SMTP seguido de perda de conexão antes da confirmação da aplicação.
        var enviador = new EnviadorQueAceitaNoMailpitMasFalha(environment, usuario, dataReferencia);
        var processador = CriarProcessador(enviador);

        var resultado = await processador.ProcessarAsync(usuario.Id, dataReferencia, CancellationToken.None);

        Assert.True(resultado.Concluido);
        Assert.Equal(1, enviador.Chamadas);

        await using var verificacao = environment.CreateDbContext();
        var persistida = await verificacao.Notificacoes.AsNoTracking().SingleAsync();
        Assert.Equal(StatusNotificacao.Enviado, persistida.Status);
        Assert.Equal(1, persistida.Tentativas);

        var totalNoMailpit = await ContarMensagensPorMessageIdAsync(messageId);
        Assert.Equal(1, totalNoMailpit);
    }

    [Fact]
    public async Task Mailpit_inacessivel_degrada_para_at_least_once_sem_perda()
    {
        await environment.ResetDatabaseAsync();

        var dataReferencia = new DateOnly(2026, 12, 10);
        var usuario = await CriarUsuarioAsync(dataReferencia);

        var configWorker = new ConfiguracaoWorker(new TimeOnly(8, 0), false, 3);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Mailpit:BaseUrl"] = "http://127.0.0.1:59999" })
            .Build();
        var confirmacao = new MailpitConfirmacaoEntregaEmail(
            new HttpClient { Timeout = TimeSpan.FromSeconds(1) },
            configuration,
            NullLogger<MailpitConfirmacaoEntregaEmail>.Instance);

        // 1ª tentativa: SMTP falha de forma ambígua e Mailpit indisponível para confirmar -> registra falha temporária (reentrega possível).
        var enviadorFalho = new EnviadorSempreFalha();
        var processador1 = new ProcessadorEmailAniversariante(
            environment.CreateDbContext(), enviadorFalho, confirmacao, TimeProvider.System, configWorker,
            CriarSmtp(), NullLogger<ProcessadorEmailAniversariante>.Instance);
        var r1 = await processador1.ProcessarAsync(usuario.Id, dataReferencia, CancellationToken.None);
        Assert.False(r1.Concluido);
        Assert.False(r1.Definitivo);

        // 2ª tentativa: SMTP aceita -> envio concluído (at-least-once, sem perda).
        var enviadorOk = new ContadorEnvio();
        var processador2 = new ProcessadorEmailAniversariante(
            environment.CreateDbContext(), enviadorOk, confirmacao, TimeProvider.System, configWorker,
            CriarSmtp(), NullLogger<ProcessadorEmailAniversariante>.Instance);
        var r2 = await processador2.ProcessarAsync(usuario.Id, dataReferencia, CancellationToken.None);
        Assert.True(r2.Concluido);
        Assert.Equal(1, enviadorOk.Chamadas);

        await using var verificacao = environment.CreateDbContext();
        var persistida = await verificacao.Notificacoes.AsNoTracking().SingleAsync();
        Assert.Equal(StatusNotificacao.Enviado, persistida.Status);
        Assert.Equal(2, persistida.Tentativas);
    }

    [Fact]
    public async Task Reprocessamento_concorrente_com_message_id_ja_aceito_nao_duplica_no_mailpit()
    {
        await environment.ResetDatabaseAsync();
        await environment.ResetMailpitAsync();

        var dataReferencia = new DateOnly(2026, 12, 10);
        var usuario = await CriarUsuarioAsync(dataReferencia);
        var messageId = MensagemAniversario.MessageId(usuario.Id, dataReferencia.Year, DominioRemetente);
        await InserirMensagemNoMailpitAsync(usuario, dataReferencia);

        // Tentativa pendente já registrada (queda antes de confirmar no banco).
        await using (var db = environment.CreateDbContext())
        {
            var notificacao = NotificacaoAniversario.Criar(usuario.Id, dataReferencia);
            notificacao.IniciarTentativa();
            db.Notificacoes.Add(notificacao);
            await db.SaveChangesAsync();
        }

        var enviador = new ContadorEnvio();
        var configWorker = new ConfiguracaoWorker(new TimeOnly(8, 0), false, 3);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Mailpit:BaseUrl"] = environment.MailpitBaseUrl })
            .Build();

        Task<ResultadoEnvioAniversario> Rodar() =>
            new ProcessadorEmailAniversariante(
                environment.CreateDbContext(),
                enviador,
                new MailpitConfirmacaoEntregaEmail(new HttpClient(), configuration, NullLogger<MailpitConfirmacaoEntregaEmail>.Instance),
                TimeProvider.System,
                configWorker,
                CriarSmtp(),
                NullLogger<ProcessadorEmailAniversariante>.Instance)
            .ProcessarAsync(usuario.Id, dataReferencia, CancellationToken.None);

        // Duas "instâncias" reprocessando a mesma entrega em paralelo.
        var resultados = await Task.WhenAll(Rodar(), Rodar());

        Assert.All(resultados, r => Assert.True(r.Concluido));
        Assert.Equal(0, enviador.Chamadas);

        var totalNoMailpit = await ContarMensagensPorMessageIdAsync(messageId);
        Assert.Equal(1, totalNoMailpit);

        await using var verificacao = environment.CreateDbContext();
        var persistida = await verificacao.Notificacoes.AsNoTracking().SingleAsync();
        Assert.Equal(StatusNotificacao.Enviado, persistida.Status);
    }

    private ProcessadorEmailAniversariante CriarProcessador(IEnviadorEmailAniversario enviador)
    {
        var configWorker = new ConfiguracaoWorker(
            new TimeOnly(8, 0),
            false,
            3);

        var smtp = CriarSmtp();

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mailpit:BaseUrl"] = environment.MailpitBaseUrl
            })
            .Build();

        var confirmacao = new MailpitConfirmacaoEntregaEmail(
            new HttpClient(),
            configuration,
            NullLogger<MailpitConfirmacaoEntregaEmail>.Instance);

        return new ProcessadorEmailAniversariante(
            environment.CreateDbContext(),
            enviador,
            confirmacao,
            TimeProvider.System,
            configWorker,
            smtp,
            NullLogger<ProcessadorEmailAniversariante>.Instance);
    }

    private static SmtpConfiguracao CriarSmtp() =>
        new(
            "localhost",
            1025,
            $"remetente@{DominioRemetente}",
            HabilitarSsl: false,
            Usuario: null,
            Senha: null);

    private async Task<Usuario> CriarUsuarioAsync(DateOnly dataReferencia)
    {
        var usuario = Usuario.Criar(
            "Ana",
            "Garantia",
            $"garantia.{Guid.NewGuid():N}@example.test",
            Genero.Feminino,
            dataReferencia.AddYears(-30),
            new[]
            {
                new DadosEndereco("89010000", "Rua Teste", "10", null, "Centro", "Blumenau", "SC", true)
            },
            TimeProvider.System);

        await using var db = environment.CreateDbContext();
        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync();
        return usuario;
    }

    private async Task InserirMensagemNoMailpitAsync(Usuario usuario, DateOnly dataReferencia)
    {
        using var http = new HttpClient { BaseAddress = new Uri(environment.MailpitBaseUrl) };
        var payload = JsonSerializer.Serialize(new
        {
            From = new { Email = "remetente@bdayflow.local", Name = "BdayFlow" },
            To = new[] { new { Email = usuario.Email, Name = usuario.Nome } },
            Subject = $"Feliz aniversário, {usuario.Nome}!",
            Text = MensagemAniversario.Texto(usuario, dataReferencia),
            HTML = MensagemAniversario.Html(usuario, dataReferencia),
            Headers = new Dictionary<string, string>
            {
                ["Message-ID"] = MensagemAniversario.MessageId(usuario.Id, dataReferencia.Year, DominioRemetente)
            }
        });
        using var response = await http.PostAsync(
            "/api/v1/send",
            new StringContent(payload, System.Text.Encoding.UTF8, "application/json"));
        response.EnsureSuccessStatusCode();
    }

    private async Task<int> ContarMensagensPorMessageIdAsync(string messageId)
    {
        using var http = new HttpClient { BaseAddress = new Uri(environment.MailpitBaseUrl) };
        var normalized = messageId.Trim('<', '>');
        using var response = await http.GetAsync($"/api/v1/search?query=Message-ID:\"{Uri.EscapeDataString(normalized)}\"");
        response.EnsureSuccessStatusCode();
        using var stream = await response.Content.ReadAsStreamAsync();
        using var json = await JsonDocument.ParseAsync(stream);
        return json.RootElement.GetProperty("messages_count").GetInt32();
    }

    private sealed class ContadorEnvio : IEnviadorEmailAniversario
    {
        public int Chamadas { get; private set; }

        public Task EnviarAsync(Usuario usuario, DateOnly dataReferencia, CancellationToken cancellationToken)
        {
            Chamadas++;
            return Task.CompletedTask;
        }
    }

    private sealed class EnviadorSempreFalha : IEnviadorEmailAniversario
    {
        public Task EnviarAsync(Usuario usuario, DateOnly dataReferencia, CancellationToken cancellationToken) =>
            throw new TimeoutException("Timeout SMTP simulado.");
    }

    private sealed class EnviadorQueAceitaNoMailpitMasFalha(
        WorkerTestEnvironment env,
        Usuario usuario,
        DateOnly dataReferencia) : IEnviadorEmailAniversario
    {
        public int Chamadas { get; private set; }

        public async Task EnviarAsync(Usuario usuarioParam, DateOnly dataRef, CancellationToken cancellationToken)
        {
            Chamadas++;
            // Entrega real no Mailpit (como o SMTP teria aceitado)...
            using var http = new HttpClient { BaseAddress = new Uri(env.MailpitBaseUrl) };
            var payload = JsonSerializer.Serialize(new
            {
                From = new { Email = "remetente@bdayflow.local", Name = "BdayFlow" },
                To = new[] { new { Email = usuario.Email, Name = usuario.Nome } },
                Subject = $"Feliz aniversário, {usuario.Nome}!",
                Text = MensagemAniversario.Texto(usuario, dataReferencia),
                HTML = MensagemAniversario.Html(usuario, dataReferencia),
                Headers = new Dictionary<string, string>
                {
                    ["Message-ID"] = MensagemAniversario.MessageId(usuario.Id, dataReferencia.Year, DominioRemetente)
                }
            });
            using var response = await http.PostAsync(
                "/api/v1/send",
                new StringContent(payload, System.Text.Encoding.UTF8, "application/json"),
                cancellationToken);
            response.EnsureSuccessStatusCode();

            // ...mas a aplicação perde a confirmação (timeout/queda de conexão) antes de gravar Enviado.
            throw new TimeoutException("Timeout SMTP simulado após aceite do servidor.");
        }
    }
}
