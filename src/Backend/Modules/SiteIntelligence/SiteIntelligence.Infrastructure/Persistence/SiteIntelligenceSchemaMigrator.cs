using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Domain.Primitives;
using Microsoft.EntityFrameworkCore;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Domain;

namespace SiteIntelligence.Infrastructure.Persistence;

/// <summary>
/// Aplica migrações EF do schema siteintel usando connection string explícita ou resolvida por tenant.
/// </summary>
public sealed class SiteIntelligenceSchemaMigrator : ISiteIntelligenceSchemaMigrator
{
    private readonly ITenantConnectionResolver _connectionResolver;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="SiteIntelligenceSchemaMigrator"/>.
    /// </summary>
    /// <param name="connectionResolver">Resolvedor de connection string do tenant.</param>
    public SiteIntelligenceSchemaMigrator(ITenantConnectionResolver connectionResolver)
    {
        _connectionResolver = connectionResolver ?? throw new ArgumentNullException(nameof(connectionResolver));
    }

    /// <inheritdoc />
    public async Task<Result> ApplyAsync(string connectionString, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return Result.Failure(SiteIntelligenceErrors.ConnectionStringRequired);
        }

        try
        {
            await using var context = new SiteIntelligenceDbContext(SiteIntelligenceDbContext.CreateOptions(connectionString));
            await context.Database.MigrateAsync(cancellationToken);
            return Result.Success();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return Result.Failure(SiteIntelligenceErrors.MigrationFailed);
        }
        catch (Exception ex)
        {
            return Result.Failure(
                Error.Failure(SiteIntelligenceErrors.MigrationFailed.Code, $"{SiteIntelligenceErrors.MigrationFailed.Description} {ex.Message}"));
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
