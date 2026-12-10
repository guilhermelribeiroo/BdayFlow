using BdayFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BdayFlow.Infrastructure.Persistence.Configurations;

public sealed class EnderecoConfiguration : IEntityTypeConfiguration<Endereco>
{
    public void Configure(EntityTypeBuilder<Endereco> builder)
    {
        // Formatos do PDF garantidos também no banco: CEP com 8 dígitos e número só com dígitos.
        builder.ToTable("enderecos", tabela =>
        {
            tabela.HasCheckConstraint("ck_enderecos_cep", "cep ~ '^[0-9]{8}$'");
            tabela.HasCheckConstraint("ck_enderecos_numero", "numero ~ '^[0-9]+$'");
        });

        builder.HasKey(x => x.Id).HasName("pk_enderecos");

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedOnAdd();

        builder.Property(x => x.UsuarioId)
            .HasColumnName("usuario_id")
            .IsRequired();

        builder.Property(x => x.Cep)
            .HasColumnName("cep")
            .HasMaxLength(Endereco.TamanhoCep)
            .IsRequired();

        builder.Property(x => x.Logradouro)
            .HasColumnName("logradouro")
            .HasMaxLength(Endereco.TamanhoMaximoLogradouro)
            .IsRequired();

        builder.Property(x => x.Numero)
            .HasColumnName("numero")
            .HasMaxLength(Endereco.TamanhoMaximoNumero)
            .IsRequired();

        builder.Property(x => x.Complemento)
            .HasColumnName("complemento")
            .HasMaxLength(Endereco.TamanhoMaximoComplemento);

        builder.Property(x => x.Bairro)
            .HasColumnName("bairro")
            .HasMaxLength(Endereco.TamanhoMaximoBairro)
            .IsRequired();

        builder.Property(x => x.Cidade)
            .HasColumnName("cidade")
            .HasMaxLength(Endereco.TamanhoMaximoCidade)
            .IsRequired();

        builder.Property(x => x.Uf)
            .HasColumnName("uf")
            .HasMaxLength(2)
            .IsRequired();

        builder.Property(x => x.Principal)
            .HasColumnName("principal")
            .IsRequired();

        // Consulta dos endereços de um usuário.
        builder.HasIndex(x => x.UsuarioId, "ix_enderecos_usuario_id");

        // No máximo um endereço principal por usuário, garantido pelo banco.
        builder.HasIndex(x => x.UsuarioId, "ux_enderecos_usuario_principal")
            .IsUnique()
            .HasFilter("principal = true");
    }
}
