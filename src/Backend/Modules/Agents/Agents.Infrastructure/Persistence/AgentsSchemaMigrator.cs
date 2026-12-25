using Agents.Application.Abstractions;
using Agents.Domain;
using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Domain.Primitives;
using Microsoft.EntityFrameworkCore;

namespace Agents.Infrastructure.Persistence;

/// <summary>
/// Aplica migrações EF do schema agents usando connection string explícita ou resolvida por tenant.
/// </summary>
public sealed class AgentsSchemaMigrator : IAgentsSchemaMigrator
{
    private readonly ITenantConnectionResolver _connectionResolver;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AgentsSchemaMigrator"/>.
    /// </summary>
    /// <param name="connectionResolver">Resolvedor de connection string do tenant.</param>
    public AgentsSchemaMigrator(ITenantConnectionResolver connectionResolver)
    {
        _connectionResolver = connectionResolver ?? throw new ArgumentNullException(nameof(connectionResolver));
    }

    /// <inheritdoc />
    public async Task<Result> ApplyAsync(string connectionString, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return Result.Failure(AgentsErrors.ConnectionStringRequired);
        }

        try
        {
            await using var context = new AgentsDbContext(AgentsDbContext.CreateOptions(connectionString));
            await context.Database.MigrateAsync(cancellationToken);
            return Result.Success();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return Result.Failure(AgentsErrors.MigrationFailed);
        }
        catch (Exception ex)
        {
            return Result.Failure(
                Error.Failure(AgentsErrors.MigrationFailed.Code, $"{AgentsErrors.MigrationFailed.Description} {ex.Message}"));
        }
    }

    /// <inheritdoc />
    public async Task<Result> ApplyForTenantAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        var connectionStringResult = await _connectionResolver.ResolveConnectionStringAsync(tenantId, cancellationToken);
        if (connectionStringResult.IsFailure)
        {
            return Result.Failure(connectionStringResult.Error);
        }

        return await ApplyAsync(connectionStringResult.Value, cancellationToken);
    }
}
