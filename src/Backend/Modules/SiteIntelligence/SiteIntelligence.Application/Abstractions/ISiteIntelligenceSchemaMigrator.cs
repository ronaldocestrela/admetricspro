using BuildingBlocks.Domain.Primitives;

namespace SiteIntelligence.Application.Abstractions;

/// <summary>
/// Aplica migrações EF do schema <c>siteintel</c> no banco dedicado do tenant.
/// </summary>
public interface ISiteIntelligenceSchemaMigrator
{
    /// <summary>
    /// Aplica migrações pendentes usando a connection string informada.
    /// </summary>
    /// <param name="connectionString">Connection string do banco do tenant.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Sucesso, <c>Site.ConnectionStringRequired</c> ou <c>Site.MigrationFailed</c>.</returns>
    Task<Result> ApplyAsync(string connectionString, CancellationToken cancellationToken = default);

    /// <summary>
    /// Resolve a connection string do tenant e aplica migrações pendentes.
    /// </summary>
    /// <param name="tenantId">Identificador do tenant.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Sucesso ou falha de resolução ou de migração.</returns>
    Task<Result> ApplyForTenantAsync(Guid tenantId, CancellationToken cancellationToken = default);
}
