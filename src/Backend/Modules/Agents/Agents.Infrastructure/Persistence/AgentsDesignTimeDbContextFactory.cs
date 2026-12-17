using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Agents.Infrastructure.Persistence;

/// <summary>
/// Fábrica de design-time para gerar migrações EF do schema agents sem provisionar tenant.
/// </summary>
public sealed class AgentsDesignTimeDbContextFactory : IDesignTimeDbContextFactory<AgentsDbContext>
{
    /// <inheritdoc />
    public AgentsDbContext CreateDbContext(string[] args) => new(
        AgentsDbContext.CreateOptions(
            "Server=localhost;Database=AdMetricsPro_AgentsDesignOnly;Trusted_Connection=True;TrustServerCertificate=True"));
}
