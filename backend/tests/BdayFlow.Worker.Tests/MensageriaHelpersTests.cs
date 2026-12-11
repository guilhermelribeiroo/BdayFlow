using System.Text;
using BdayFlow.Infrastructure.Messaging;
using BdayFlow.Worker.Filas;
using RabbitMQ.Client;
using Xunit;

namespace BdayFlow.Worker.Tests;

public sealed class MensageriaHelpersTests
{
    [Fact]
    public void AplicarCorrelationId_preenche_propriedade_e_header()
    {
        var propriedades = new FakeBasicProperties();

        CabecalhosMensagem.AplicarCorrelationId(propriedades, "trace-123");

        Assert.Equal("trace-123", propriedades.CorrelationId);
        Assert.Equal("trace-123", propriedades.Headers[CabecalhosMensagem.CorrelationId]);
    }

    [Fact]
    public void AplicarCorrelationId_nao_altera_quando_vazio()
    {
        var propriedades = new FakeBasicProperties();

        CabecalhosMensagem.AplicarCorrelationId(propriedades, "  ");

        Assert.Null(propriedades.CorrelationId);
        Assert.Empty(propriedades.Headers);
    }

    [Fact]
    public void ObterCorrelationId_prefere_propriedade_sobre_header()
    {
        var propriedades = new FakeBasicProperties
        {
            CorrelationId = "propriedade",
            Headers = new Dictionary<string, object> { [CabecalhosMensagem.CorrelationId] = "header" }
        };

        Assert.Equal("propriedade", ConsumoMensagens.ObterCorrelationId(propriedades));
    }

    [Fact]
    public void ObterCorrelationId_le_header_como_texto()
    {
        var propriedades = new FakeBasicProperties
        {
            Headers = new Dictionary<string, object> { [CabecalhosMensagem.CorrelationId] = "trace-texto" }
        };

        Assert.Equal("trace-texto", ConsumoMensagens.ObterCorrelationId(propriedades));
    }

    [Fact]
    public void ObterCorrelationId_le_header_como_bytes()
    {
        var propriedades = new FakeBasicProperties
        {
            Headers = new Dictionary<string, object>
            {
                [CabecalhosMensagem.CorrelationId] = Encoding.UTF8.GetBytes("trace-bytes")
            }
        };

        Assert.Equal("trace-bytes", ConsumoMensagens.ObterCorrelationId(propriedades));
    }

    [Fact]
    public void ObterCorrelationId_retorna_null_quando_nao_ha_correlacao()
    {
        Assert.Null(ConsumoMensagens.ObterCorrelationId(null));
        Assert.Null(ConsumoMensagens.ObterCorrelationId(new FakeBasicProperties()));
    }
}

/// <summary>Implementação mínima de <see cref="IBasicProperties"/> para testar os helpers sem broker.</summary>
internal sealed class FakeBasicProperties : IBasicProperties
{
    public ushort ProtocolClassId => 60;

    public string ProtocolClassName => "basic";

    public string AppId { get; set; } = null!;

    public string ClusterId { get; set; } = null!;

    public string ContentEncoding { get; set; } = null!;

    public string ContentType { get; set; } = null!;

    public string CorrelationId { get; set; } = null!;

    public byte DeliveryMode { get; set; }

    public string Expiration { get; set; } = null!;

    public IDictionary<string, object> Headers { get; set; } = new Dictionary<string, object>();

    public string MessageId { get; set; } = null!;

    public bool Persistent { get; set; }

    public byte Priority { get; set; }

    public string ReplyTo { get; set; } = null!;

    public PublicationAddress ReplyToAddress { get; set; } = null!;

    public AmqpTimestamp Timestamp { get; set; }

    public string Type { get; set; } = null!;

    public string UserId { get; set; } = null!;

    public void ClearAppId() => AppId = null!;

    public void ClearClusterId() => ClusterId = null!;

    public void ClearContentEncoding() => ContentEncoding = null!;

    public void ClearContentType() => ContentType = null!;

    public void ClearCorrelationId() => CorrelationId = null!;

    public void ClearDeliveryMode() => DeliveryMode = default;

    public void ClearExpiration() => Expiration = null!;

    public void ClearHeaders() => Headers = null!;

    public void ClearMessageId() => MessageId = null!;

    public void ClearPriority() => Priority = default;

    public void ClearReplyTo() => ReplyTo = null!;

    public void ClearTimestamp() => Timestamp = default;

    public void ClearType() => Type = null!;

    public void ClearUserId() => UserId = null!;

    public bool IsAppIdPresent() => AppId is not null;

    public bool IsClusterIdPresent() => ClusterId is not null;

    public bool IsContentEncodingPresent() => ContentEncoding is not null;

    public bool IsContentTypePresent() => ContentType is not null;

    public bool IsCorrelationIdPresent() => CorrelationId is not null;

    public bool IsDeliveryModePresent() => DeliveryMode != default;

    public bool IsExpirationPresent() => Expiration is not null;

    public bool IsHeadersPresent() => Headers is not null;

    public bool IsMessageIdPresent() => MessageId is not null;

    public bool IsPriorityPresent() => Priority != default;

    public bool IsReplyToPresent() => ReplyTo is not null;

    public bool IsTimestampPresent() => Timestamp.UnixTime != 0;

    public bool IsTypePresent() => Type is not null;

    public bool IsUserIdPresent() => UserId is not null;
}
