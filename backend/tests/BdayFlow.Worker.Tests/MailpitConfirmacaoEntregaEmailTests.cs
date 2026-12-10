using System.Text.Json;
using BdayFlow.Domain.Entities;
using BdayFlow.Domain.Enums;
using BdayFlow.Worker.Servicos;
using BdayFlow.Worker.Tests.Support;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BdayFlow.Worker.Tests;

[Collection(WorkerTestCollection.Name)]
public sealed class MailpitConfirmacaoEntregaEmailTests(WorkerTestEnvironment environment)
{
    [Fact]
    public async Task Confirma_entrega_quando_message_id_deterministico_existe_no_mailpit()
    {
        await environment.ResetMailpitAsync();

        var usuario = CriarUsuario();
        var dataReferencia = new DateOnly(2026, 12, 10);
        var messageId = MensagemAniversario.MessageId(usuario.Id, dataReferencia.Year);

        using (var http = new HttpClient { BaseAddress = new Uri(environment.MailpitBaseUrl) })
        {
            var payload = JsonSerializer.Serialize(new
            {
                From = new { Email = "remetente@bdayflow.local", Name = "BdayFlow" },
                To = new[] { new { Email = usuario.Email, Name = usuario.Nome } },
                Subject = "Teste Mailpit",
                Text = "corpo",
                Headers = new Dictionary<string, string> { ["Message-ID"] = messageId }
            });
            using var response = await http.PostAsync(
                "/api/v1/send",
                new StringContent(payload, System.Text.Encoding.UTF8, "application/json"));
            response.EnsureSuccessStatusCode();
        }

        var confirmacao = CriarConfirmacao(environment.MailpitBaseUrl);
        var existe = await confirmacao.JaEntregueAsync(messageId, CancellationToken.None);

        Assert.True(existe);
    }

    [Fact]
    public async Task Nao_confirma_quando_message_id_ainda_nao_existe_no_mailpit()
    {
        await environment.ResetMailpitAsync();

        var confirmacao = CriarConfirmacao(environment.MailpitBaseUrl);
        var existe = await confirmacao.JaEntregueAsync(
            MensagemAniversario.MessageId(99999, 2026),
            CancellationToken.None);

        Assert.False(existe);
    }

    [Fact]
    public async Task Sem_base_url_configurada_nao_confirma_e_degrada_para_fallback()
    {
        var confirmacao = CriarConfirmacao(baseUrl: null);
        var existe = await confirmacao.JaEntregueAsync(
            MensagemAniversario.MessageId(1, 2026),
            CancellationToken.None);

        Assert.False(existe);
    }

    [Fact]
    public async Task Mailpit_inacessivel_nao_confirma_e_degrada_para_fallback()
    {
        // Porta sem listener: simula Mailpit fora do ar/indisponível.
        var confirmacao = CriarConfirmacao("http://127.0.0.1:59999");
        var existe = await confirmacao.JaEntregueAsync(
            MensagemAniversario.MessageId(1, 2026),
            CancellationToken.None);

        Assert.False(existe);
    }

    private static MailpitConfirmacaoEntregaEmail CriarConfirmacao(string? baseUrl)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mailpit:BaseUrl"] = baseUrl
            })
            .Build();

        return new MailpitConfirmacaoEntregaEmail(
            new HttpClient { Timeout = TimeSpan.FromSeconds(2) },
            configuration,
            NullLogger<MailpitConfirmacaoEntregaEmail>.Instance);
    }

    private static Usuario CriarUsuario() =>
        Usuario.Criar(
            "Ana",
            "Mailpit",
            $"ana.{Guid.NewGuid():N}@example.test",
            Genero.Feminino,
            new DateOnly(1990, 12, 10),
            new[]
            {
                new DadosEndereco("89010000", "Rua Teste", "10", null, "Centro", "Blumenau", "SC", true)
            },
            TimeProvider.System);
}
