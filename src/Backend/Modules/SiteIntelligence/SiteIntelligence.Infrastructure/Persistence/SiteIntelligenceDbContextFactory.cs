using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Domain.Primitives;
using BuildingBlocks.Infrastructure.Persistence;

namespace SiteIntelligence.Infrastructure.Persistence;

/// <summary>
/// Fábrica que instancia <see cref="SiteIntelligenceDbContext"/> com connection string resolvida por tenant.
/// </summary>
public sealed class SiteIntelligenceDbContextFactory : ITenantDbContextFactory<SiteIntelligenceDbContext>
{
    private readonly ITenantConnectionResolver _connectionResolver;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="SiteIntelligenceDbContextFactory"/>.
    /// </summary>
    /// <param name="connectionResolver">Resolvedor de connection string do tenant.</param>
    public SiteIntelligenceDbContextFactory(ITenantConnectionResolver connectionResolver)
    {
        _connectionResolver = connectionResolver ?? throw new ArgumentNullException(nameof(connectionResolver));
    }

    /// <inheritdoc />
    public async Task<Result<SiteIntelligenceDbContext>> CreateDbContextAsync(CancellationToken cancellationToken = default)
    {
        var connectionStringResult = await _connectionResolver.ResolveCurrentTenantConnectionStringAsync(cancellationToken);
        if (connectionStringResult.IsFailure)
        {
            return Result<SiteIntelligenceDbContext>.Failure(connectionStringResult.Error);
        }

        return CreateContext(connectionStringResult.Value);
    }

    /// <inheritdoc />
    public async Task<Result<SiteIntelligenceDbContext>> CreateDbContextAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        var connectionStringResult = await _connectionResolver.ResolveConnectionStringAsync(tenantId, cancellationToken);
        if (connectionStringResult.IsFailure)
        {
            return Result<SiteIntelligenceDbContext>.Failure(connectionStringResult.Error);
        }

        return CreateContext(connectionStringResult.Value);
    }

    private static Result<SiteIntelligenceDbContext> CreateContext(string connectionString)
    {
        try
        {
            var options = SiteIntelligenceDbContext.CreateOptions(connectionString);
            return Result<SiteIntelligenceDbContext>.Success(new SiteIntelligenceDbContext(options));
        }
        catch (Exception ex)
        {
            return Result<SiteIntelligenceDbContext>.Failure(
                Error.Failure("Site.DbContextCreationFailed", $"Falha ao criar SiteIntelligenceDbContext: {ex.Message}"));
        }
    }
}
