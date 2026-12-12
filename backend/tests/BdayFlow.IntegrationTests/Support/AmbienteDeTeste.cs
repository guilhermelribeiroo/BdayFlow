using BdayFlow.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Xunit;

namespace BdayFlow.IntegrationTests.Support;

/// <summary>
/// Sobe um PostgreSQL real em container e a API em memória apontando para ele.
/// Compartilhado por todos os testes da coleção "api" (um container por execução).
/// Exige Docker em execução.
/// </summary>
public sealed class AmbienteDeTeste : IAsyncLifetime
{
    private readonly PostgreSqlContainer _banco = new PostgreSqlBuilder()
        .WithImage("postgres:16.16-alpine")
        .Build();

    private WebApplicationFactory<Program>? _fabrica;

    public HttpClient Cliente { get; private set; } = null!;
    public IServiceProvider Services => _fabrica!.Services;

    public async Task InitializeAsync()
    {
        await _banco.StartAsync();

        // Variáveis de ambiente são lidas pelo WebApplication.CreateBuilder antes de qualquer outra fonte,
        // o que garante que o Program enxergue a connection string do container.
        Environment.SetEnvironmentVariable("ConnectionStrings__Default", _banco.GetConnectionString());
        Environment.SetEnvironmentVariable("Database__Inicializar", "false");

        _fabrica = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.UseEnvironment("Testing"));

        await PrepararEsquemaAsync();

        Cliente = _fabrica.CreateClient();
    }

    public async Task DisposeAsync()
    {
        Cliente?.Dispose();

        if (_fabrica is not null)
            await _fabrica.DisposeAsync();

        await _banco.DisposeAsync();

        Environment.SetEnvironmentVariable("ConnectionStrings__Default", null);
        Environment.SetEnvironmentVariable("Database__Inicializar", null);
    }

    /// <summary>
    /// Aplica as migrations quando existirem; antes de a migration inicial ser gerada,
    /// cria o esquema a partir do modelo (inclui índices e check constraints).
    /// </summary>
    private async Task PrepararEsquemaAsync()
    {
        using var escopo = _fabrica!.Services.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        if (db.Database.GetMigrations().Any())
            await db.Database.MigrateAsync();
        else
            await db.Database.EnsureCreatedAsync();
    }
}

[CollectionDefinition(Nome)]
public sealed class ColecaoApi : ICollectionFixture<AmbienteDeTeste>
{
    public const string Nome = "api";
}
