using BdayFlow.Domain.Entities;
using BdayFlow.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BdayFlow.Infrastructure.Persistence;

/// <summary>
/// Aplica as migrations na subida e, quando habilitado por configuração
/// (<c>Database:SeedDemo</c>), garante os dados de exemplo.
/// O seed é feito em código (e não com HasData) porque precisa de ao menos um
/// aniversariante na data de execução, que muda todo dia.
/// </summary>
public static class DatabaseInitializer
{
    public const string EmailAniversarianteHoje = "aniversariante.hoje@exemplo.com";

    public static async Task InicializarAsync(
        IServiceProvider services,
        bool incluirDadosDeExemplo,
        CancellationToken cancellationToken = default)
    {
        using var escopo = services.CreateScope();

        var db = escopo.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var relogio = escopo.ServiceProvider.GetRequiredService<TimeProvider>();

        await db.Database.MigrateAsync(cancellationToken);

        // Migrations sempre; dados fictícios só quando explicitamente habilitados.
        // Em produção, um banco real não recebe personas de demonstração por engano.
        if (incluirDadosDeExemplo)
            await SeedAsync(db, relogio, cancellationToken);
    }

    public static async Task SeedAsync(
        ApplicationDbContext db,
        TimeProvider relogio,
        CancellationToken cancellationToken = default)
    {
        var hoje = DateOnly.FromDateTime(relogio.GetLocalNow().DateTime);
        var nascimentoHoje = NascimentoComAniversarioEm(hoje, anosAtras: 30);

        // Sempre mantém um aniversariante "de hoje", mesmo que o banco seja antigo.
        var aniversariante = await db.Usuarios
            .FirstOrDefaultAsync(u => u.Email == EmailAniversarianteHoje, cancellationToken);

        if (aniversariante is null)
        {
            db.Usuarios.Add(Usuario.Criar(
                "Ana", "Aniversariante", EmailAniversarianteHoje, Genero.Feminino, nascimentoHoje,
                new[] { NovoEndereco("89010000", "Rua XV de Novembro", "100", "Centro", "Blumenau", "SC") },
                relogio));
        }
        else if (aniversariante.DataNascimento != nascimentoHoje)
        {
            aniversariante.Atualizar(
                aniversariante.Nome, aniversariante.Sobrenome, aniversariante.Email,
                aniversariante.Genero, nascimentoHoje, relogio);
        }

        // Demais usuários de exemplo, só quando o banco não tem outros usuários.
        var haOutros = await db.Usuarios
            .AnyAsync(u => u.Email != EmailAniversarianteHoje, cancellationToken);

        if (!haOutros)
        {
            db.Usuarios.AddRange(
                Usuario.Criar(
                    "Bruno", "Bissexto", "bruno.bissexto@exemplo.com", Genero.Masculino,
                    new DateOnly(2000, 2, 29),
                    new[] { NovoEndereco("01001000", "Praça da Sé", "1", "Sé", "São Paulo", "SP") },
                    relogio),
                Usuario.Criar(
                    "Carla", "Dois Endereços", "carla.enderecos@exemplo.com", Genero.Feminino,
                    new DateOnly(1990, 6, 15),
                    new[]
                    {
                        NovoEndereco("88010400", "Rua Felipe Schmidt", "200", "Centro", "Florianópolis", "SC", principal: true),
                        NovoEndereco("30140071", "Avenida Afonso Pena", "300", "Centro", "Belo Horizonte", "MG", principal: false)
                    },
                    relogio),
                Usuario.Criar(
                    "Daniel", "Souza", "daniel.souza@exemplo.com", Genero.Outro,
                    new DateOnly(1985, 11, 30),
                    new[] { NovoEndereco("20040020", "Rua da Assembleia", "10", "Centro", "Rio de Janeiro", "RJ") },
                    relogio),
                Usuario.Criar(
                    "Elisa", "Ferreira", "elisa.ferreira@exemplo.com", Genero.PrefiroNaoInformar,
                    new DateOnly(2005, 3, 10),
                    new[] { NovoEndereco("89010000", "Rua XV de Novembro", "500", "Centro", "Blumenau", "SC") },
                    relogio));
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Data de nascimento cujo dia e mês são os de <paramref name="referencia"/>.
    /// Em 29/02 procura um ano bissexto para não cair em 28/02.
    /// </summary>
    internal static DateOnly NascimentoComAniversarioEm(DateOnly referencia, int anosAtras)
    {
        var ano = referencia.Year - anosAtras;

        while (referencia.Month == 2 && referencia.Day == 29 && !DateTime.IsLeapYear(ano))
            ano--;

        return new DateOnly(ano, referencia.Month, referencia.Day);
    }

    private static DadosEndereco NovoEndereco(
        string cep, string logradouro, string numero, string bairro, string cidade, string uf,
        bool principal = true) =>
        new(cep, logradouro, numero, null, bairro, cidade, uf, principal);
}
