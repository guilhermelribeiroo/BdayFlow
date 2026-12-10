using BdayFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BdayFlow.Infrastructure.Persistence.Configurations;

public sealed class NotificacaoAniversarioConfiguration
    : IEntityTypeConfiguration<NotificacaoAniversario>
{
    public void Configure(EntityTypeBuilder<NotificacaoAniversario> builder)
    {
        builder.ToTable("notificacoes_aniversario");

        builder.HasKey(x => x.Id).HasName("pk_notificacoes_aniversario");

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedOnAdd();

        builder.Property(x => x.UsuarioId)
            .HasColumnName("usuario_id")
            .IsRequired();

        builder.Property(x => x.Ano)
            .HasColumnName("ano")
            .IsRequired();

        builder.Property(x => x.DataReferencia)
            .HasColumnName("data_referencia")
            .IsRequired();

        builder.Property(x => x.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(x => x.Tentativas)
            .HasColumnName("tentativas")
            .IsRequired();

        builder.Property(x => x.DataEnvio)
            .HasColumnName("data_envio");

        builder.Property(x => x.Erro)
            .HasColumnName("erro");

        // Um usuário só é parabenizado uma vez por ano: garantia no banco (PDF, 3.1 e 5.2).
        builder.HasIndex(x => new { x.UsuarioId, x.Ano })
            .IsUnique()
            .HasDatabaseName("ux_notificacoes_usuario_ano");

        // Decisão: o histórico é removido junto com o usuário (ver docs/decisoes.md).
        builder.HasOne(x => x.Usuario)
            .WithMany()
            .HasForeignKey(x => x.UsuarioId)
            .HasConstraintName("fk_notificacoes_usuarios")
            .OnDelete(DeleteBehavior.Cascade);
    }
}
