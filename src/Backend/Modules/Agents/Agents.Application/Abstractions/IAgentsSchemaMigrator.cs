using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Abstractions;

/// <summary>
/// Aplica migrações EF do schema <c>agents</c> no banco dedicado do tenant.
/// </summary>
public interface IAgentsSchemaMigrator
{
    /// <summary>
    /// Aplica migrações pendentes usando a connection string informada.
    /// </summary>
    /// <param name="connectionString">Connection string do banco do tenant.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Sucesso, <c>Agents.ConnectionStringRequired</c> ou <c>Agents.MigrationFailed</c>.</returns>
    Task<Result> ApplyAsync(string connectionString, CancellationToken cancellationToken = default);

    /// <summary>
    /// Resolve a connection string do tenant e aplica migrações pendentes.
    /// </summary>
    /// <param name="tenantId">Identificador do tenant.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Sucesso ou falha de resolução ou de migração.</returns>
    Task<Result> ApplyForTenantAsync(Guid tenantId, CancellationToken cancellationToken = default);
}
