using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Infrastructure.Persistence;

/// <summary>
/// Contexto EF Core exclusivo do bounded context SiteIntelligence no banco dedicado do tenant.
/// </summary>
public sealed class SiteIntelligenceDbContext : DbContext
{
    /// <summary>
    /// Inicializa uma nova instância de <see cref="SiteIntelligenceDbContext"/>.
    /// </summary>
    /// <param name="options">Opções configuradas com connection string e histórico de migrações do schema siteintel.</param>
    public SiteIntelligenceDbContext(DbContextOptions<SiteIntelligenceDbContext> options)
        : base(options)
    {
    }

    /// <summary>
    /// Obtém o conjunto de relatórios de SEO e GEO.
    /// </summary>
    public DbSet<SiteReport> SiteReports => Set<SiteReport>();

    /// <summary>
    /// Obtém o conjunto de achados dos relatórios.
    /// </summary>
    public DbSet<SiteFinding> SiteFindings => Set<SiteFinding>();

    /// <summary>
    /// Obtém o conjunto de ações da síntese dos relatórios.
    /// </summary>
    public DbSet<SiteReportAction> SiteReportActions => Set<SiteReportAction>();

    /// <summary>
    /// Obtém o conjunto de metadados dos snapshots de crawl.
    /// </summary>
    public DbSet<SiteCrawlSnapshotRecord> SiteCrawlSnapshots => Set<SiteCrawlSnapshotRecord>();

    /// <summary>
    /// Cria opções SQL Server com schema padrão <c>siteintel</c> e histórico de migrações isolado.
    /// </summary>
    /// <param name="connectionString">Connection string do banco do tenant.</param>
    /// <returns>Opções prontas para instanciar o contexto.</returns>
    public static DbContextOptions<SiteIntelligenceDbContext> CreateOptions(string connectionString)
    {
        return new DbContextOptionsBuilder<SiteIntelligenceDbContext>()
            .UseSqlServer(connectionString, sql =>
            {
                sql.MigrationsHistoryTable("__EFMigrationsHistory", "siteintel");
                sql.MigrationsAssembly(typeof(SiteIntelligenceDbContext).Assembly.FullName);
            })
            .ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning))
            .Options;
    }

    /// <inheritdoc />
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>()
            .HaveConversion<UtcDateTimeValueConverter>();
        configurationBuilder.Properties<DateTime?>()
            .HaveConversion<NullableUtcDateTimeValueConverter>();
    }

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("siteintel");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SiteIntelligenceDbContext).Assembly);
    }
}
