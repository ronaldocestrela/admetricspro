using Microsoft.EntityFrameworkCore.Design;

namespace SiteIntelligence.Infrastructure.Persistence;

/// <summary>
/// Fábrica de design-time para gerar migrações EF do schema siteintel sem provisionar tenant.
/// </summary>
public sealed class SiteIntelligenceDesignTimeDbContextFactory : IDesignTimeDbContextFactory<SiteIntelligenceDbContext>
{
    /// <inheritdoc />
    public SiteIntelligenceDbContext CreateDbContext(string[] args) => new(
        SiteIntelligenceDbContext.CreateOptions(
            "Server=localhost;Database=AdMetricsPro_SiteIntelDesignOnly;Trusted_Connection=True;TrustServerCertificate=True"));
}
