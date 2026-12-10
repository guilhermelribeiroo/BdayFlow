using BdayFlow.Domain.Entities;
using BdayFlow.Infrastructure.Messaging.Outbox;
using Microsoft.EntityFrameworkCore;

namespace BdayFlow.Infrastructure.Persistence;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Endereco> Enderecos => Set<Endereco>();
    public DbSet<NotificacaoAniversario> Notificacoes => Set<NotificacaoAniversario>();
    public DbSet<MensagemOutbox> MensagensOutbox => Set<MensagemOutbox>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }
}
