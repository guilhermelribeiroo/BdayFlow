using BdayFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BdayFlow.Infrastructure.Persistence.Configurations;

public class UsuarioConfiguration : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> builder)
    {
        // O domínio grava o e-mail em minúsculas. O check constraint garante isso no banco,
        // e com o índice único o banco passa a impedir e-mails repetidos sem diferenciar maiúsculas.
        builder.ToTable("usuarios", tabela =>
            tabela.HasCheckConstraint("ck_usuarios_email_minusculo", "email = lower(email)"));

        builder.HasKey(x => x.Id).HasName("pk_usuarios");

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedOnAdd();

        builder.Property(x => x.Nome)
            .HasColumnName("nome")
            .HasMaxLength(Usuario.TamanhoMaximoNome)
            .IsRequired();

        builder.Property(x => x.Sobrenome)
            .HasColumnName("sobrenome")
            .HasMaxLength(Usuario.TamanhoMaximoNome)
            .IsRequired();

        builder.Property(x => x.Email)
            .HasColumnName("email")
            .HasMaxLength(Usuario.TamanhoMaximoEmail)
            .IsRequired();

        builder.HasIndex(x => x.Email)
            .IsUnique()
            .HasDatabaseName("ux_usuarios_email");

        builder.Property(x => x.Genero)
            .HasColumnName("genero")
            .HasConversion<string>()
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(x => x.DataNascimento)
            .HasColumnName("data_nascimento")
            .IsRequired();

        builder.Property(x => x.DataCadastro)
            .HasColumnName("data_cadastro")
            .IsRequired();

        builder.Property(x => x.DataAtualizacao)
            .HasColumnName("data_atualizacao")
            .IsRequired();

        // Remover o usuário remove seus endereços (PDF, seção 3.3).
        builder.HasMany(x => x.Enderecos)
            .WithOne(x => x.Usuario)
            .HasForeignKey(x => x.UsuarioId)
            .HasConstraintName("fk_enderecos_usuarios")
            .OnDelete(DeleteBehavior.Cascade);

        // A coleção pública é somente leitura; o EF usa o campo privado.
        builder.Navigation(x => x.Enderecos)
            .HasField("_enderecos")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
