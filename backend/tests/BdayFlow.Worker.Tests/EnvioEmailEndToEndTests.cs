using System.Text.Json;
using BdayFlow.Application.Rotinas;
using BdayFlow.Domain.Entities;
using BdayFlow.Domain.Enums;
using BdayFlow.Infrastructure.Messaging;
using BdayFlow.Infrastructure.Persistence;
using BdayFlow.Worker.Servicos;
using BdayFlow.Worker.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace BdayFlow.Worker.Tests;

/// <summary>
/// Fluxo completo do Worker: rotina -> outbox -> RabbitMQ -> consumidor -> SMTP real -> Mailpit.
/// Diferente dos demais testes, não substitui o <see cref="EnviadorEmailSmtp"/> por um fake.
/// </summary>
[Collection(WorkerTestCollection.Name)]
public sealed class EnvioEmailEndToEndTests(WorkerTestEnvironment environment)
{
    private const string DominioRemetente = "e2e.bdayflow.test";
    private const string Remetente = $"parabens@{DominioRemetente}";

    [Fact]
    public async Task Rotina_entrega_email_real_no_mailpit_com_message_id_do_dominio_configurado()
    {
        await environment.ResetDatabaseAsync();
        await environment.ResetQueuesAsync();
        await environment.ResetMailpitAsync();

        var dataReferencia = DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime);
        var usuario = await CriarUsuarioAsync(dataReferencia);

        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = environment.ConnectionString,
            ["RabbitMq:Host"] = environment.RabbitHost,
            ["RabbitMq:Port"] = environment.RabbitPort.ToString(),
            ["RabbitMq:User"] = "worker-tests",
            ["RabbitMq:Password"] = "worker-tests",
            ["Agendador:Horario"] = "23:59",
            ["FusoHorario:Id"] = "America/Sao_Paulo",
            ["Agendador:ExecutarNaInicializacao"] = "false",
            ["Notificacoes:MaxTentativas"] = "3",
            ["Outbox:IntervaloMs"] = "50",
            ["Smtp:Host"] = environment.MailpitHost,
            ["Smtp:Port"] = environment.MailpitSmtpPort.ToString(),
            ["Smtp:Remetente"] = Remetente,
            ["Mailpit:BaseUrl"] = environment.MailpitBaseUrl
        });
        builder.Services.AddBdayFlowWorker(builder.Configuration, incluirAgendador: false);
        builder.Services.Replace(ServiceDescriptor.Singleton<IRetryDelayPolicy>(
            new ExponentialRetryDelayPolicy(TimeSpan.FromMilliseconds(40))));

        var host = builder.Build();
        try
        {
            await host.StartAsync();
            environment.MarkTopologyCreated();

            await PublicarRotinaAsync(host, dataReferencia);

            var notificacao = await AguardarNotificacaoEnviadaAsync(usuario.Id, dataReferencia.Year);
            Assert.Equal(StatusNotificacao.Enviado, notificacao.Status);
            Assert.Equal(1, notificacao.Tentativas);

            var messageId = MensagemAniversario.MessageId(
                usuario.Id,
                dataReferencia.Year,
                DominioRemetente);
            var mensagem = await AguardarMensagemNoMailpitAsync(messageId);

            Assert.Equal(
                messageId.Trim('<', '>'),
                mensagem.GetProperty("MessageID").GetString()!.Trim('<', '>'));
            Assert.Equal(Remetente, mensagem.GetProperty("From").GetProperty("Address").GetString());
            Assert.Equal(
                usuario.Email,
                mensagem.GetProperty("To")[0].GetProperty("Address").GetString());
            Assert.Contains(usuario.Nome, mensagem.GetProperty("Subject").GetString());
            Assert.Contains(
                $"{MensagemAniversario.Idade(usuario, dataReferencia)} anos",
                mensagem.GetProperty("Text").GetString());
            Assert.Contains(usuario.Nome, mensagem.GetProperty("HTML").GetString());
        }
        finally
        {
            await host.StopAsync();
            host.Dispose();
        }
    }

    private static async Task PublicarRotinaAsync(IHost host, DateOnly dataReferencia)
    {
        using var escopo = host.Services.CreateScope();
        var publisher = escopo.ServiceProvider.GetRequiredService<IExecucaoRotinaPublisher>();
        await publisher.PublicarAsync(dataReferencia);
    }

    private async Task<Usuario> CriarUsuarioAsync(DateOnly dataReferencia)
    {
        var usuario = Usuario.Criar(
            "Ana E2E",
            "Mailpit",
            $"e2e.{Guid.NewGuid():N}@example.test",
            Genero.Feminino,
            dataReferencia.AddYears(-30),
            new[]
            {
                new DadosEndereco(
                    "89010000",
                    "Rua Teste",
                    "10",
                    null,
                    "Centro",
                    "Blumenau",
                    "SC",
                    true)
            },
            TimeProvider.System);

        await using var db = environment.CreateDbContext();
        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync();
        return usuario;
    }

    private async Task<NotificacaoAniversario> AguardarNotificacaoEnviadaAsync(
        long usuarioId,
        int ano)
    {
        var limite = DateTime.UtcNow.AddSeconds(20);
        while (DateTime.UtcNow < limite)
        {
            await using var db = environment.CreateDbContext();
            var notificacao = await db.Notificacoes
                .AsNoTracking()
                .SingleOrDefaultAsync(item => item.UsuarioId == usuarioId && item.Ano == ano);

            if (notificacao is { Status: StatusNotificacao.Enviado })
                return notificacao;

            await Task.Delay(TimeSpan.FromMilliseconds(50));
        }

        throw new TimeoutException(
            $"A notificação do usuário {usuarioId} no ano {ano} não foi enviada.");
    }

    private async Task<JsonElement> AguardarMensagemNoMailpitAsync(string messageId)
    {
        var normalizado = messageId.Trim('<', '>');
        var limite = DateTime.UtcNow.AddSeconds(15);
        using var http = new HttpClient { BaseAddress = new Uri(environment.MailpitBaseUrl) };

        while (DateTime.UtcNow < limite)
        {
            using var busca = await http.GetAsync(
                $"/api/v1/search?query=Message-ID:\"{Uri.EscapeDataString(normalizado)}\"");
            busca.EnsureSuccessStatusCode();

            using var buscaJson = JsonDocument.Parse(await busca.Content.ReadAsStringAsync());
            var raiz = buscaJson.RootElement;
            if (raiz.TryGetProperty("messages_count", out var total) && total.GetInt32() > 0)
            {
                var id = raiz.GetProperty("messages")[0].GetProperty("ID").GetString();
                using var detalhe = await http.GetAsync($"/api/v1/message/{id}");
                detalhe.EnsureSuccessStatusCode();

                using var detalheJson = JsonDocument.Parse(
                    await detalhe.Content.ReadAsStringAsync());
                return detalheJson.RootElement.Clone();
            }

            await Task.Delay(TimeSpan.FromMilliseconds(50));
        }

        throw new TimeoutException(
            $"O e-mail com Message-ID {messageId} não chegou ao Mailpit.");
    }
}
