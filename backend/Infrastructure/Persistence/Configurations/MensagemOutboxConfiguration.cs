using BdayFlow.Infrastructure.Messaging.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BdayFlow.Infrastructure.Persistence.Configurations;

public sealed class MensagemOutboxConfiguration : IEntityTypeConfiguration<MensagemOutbox>
{
    public void Configure(EntityTypeBuilder<MensagemOutbox> builder)
    {
        builder.ToTable("mensagens_outbox");

        builder.HasKey(x => x.Id).HasName("pk_mensagens_outbox");

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(x => x.Fila)
            .HasColumnName("fila")
            .HasMaxLength(MensagemOutbox.TamanhoMaximoFila)
            .IsRequired();

        builder.Property(x => x.FilaDeadLetter)
            .HasColumnName("fila_dead_letter")
            .HasMaxLength(MensagemOutbox.TamanhoMaximoFila)
            .IsRequired();

        builder.Property(x => x.Tipo)
            .HasColumnName("tipo")
            .HasMaxLength(MensagemOutbox.TamanhoMaximoTipo)
            .IsRequired();

        builder.Property(x => x.Payload)
            .HasColumnName("payload")
            .IsRequired();

        builder.Property(x => x.CorrelationId)
            .HasColumnName("correlation_id")
            .HasMaxLength(MensagemOutbox.TamanhoMaximoCorrelationId);

        builder.Property(x => x.CriadoEm)
            .HasColumnName("criado_em")
            .IsRequired();

        builder.Property(x => x.ProcessadoEm)
            .HasColumnName("processado_em");

        builder.Property(x => x.Tentativas)
            .HasColumnName("tentativas")
            .IsRequired();

        builder.Property(x => x.UltimoErro)
            .HasColumnName("ultimo_erro");

        builder.HasIndex(x => x.CriadoEm, "ix_mensagens_outbox_pendentes")
            .HasFilter("processado_em IS NULL");
    }
}
