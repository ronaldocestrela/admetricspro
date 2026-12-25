using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Domain.Primitives;
using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Agents.Infrastructure.Persistence;

/// <summary>
/// Fábrica que instancia <see cref="AgentsDbContext"/> com connection string resolvida por tenant.
/// </summary>
public sealed class AgentsDbContextFactory : ITenantDbContextFactory<AgentsDbContext>
{
    private readonly ITenantConnectionResolver _connectionResolver;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AgentsDbContextFactory"/>.
    /// </summary>
    /// <param name="connectionResolver">Resolvedor de connection string do tenant.</param>
    public AgentsDbContextFactory(ITenantConnectionResolver connectionResolver)
    {
        _connectionResolver = connectionResolver ?? throw new ArgumentNullException(nameof(connectionResolver));
    }

    /// <inheritdoc />
    public async Task<Result<AgentsDbContext>> CreateDbContextAsync(CancellationToken cancellationToken = default)
    {
        var connectionStringResult = await _connectionResolver.ResolveCurrentTenantConnectionStringAsync(cancellationToken);
        if (connectionStringResult.IsFailure)
        {
            return Result<AgentsDbContext>.Failure(connectionStringResult.Error);
        }

        return CreateContext(connectionStringResult.Value);
    }

    /// <inheritdoc />
    public async Task<Result<AgentsDbContext>> CreateDbContextAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        var connectionStringResult = await _connectionResolver.ResolveConnectionStringAsync(tenantId, cancellationToken);
        if (connectionStringResult.IsFailure)
        {
            return Result<AgentsDbContext>.Failure(connectionStringResult.Error);
        }

        return CreateContext(connectionStringResult.Value);
    }

    private static Result<AgentsDbContext> CreateContext(string connectionString)
    {
        try
        {
            var options = AgentsDbContext.CreateOptions(connectionString);
            return Result<AgentsDbContext>.Success(new AgentsDbContext(options));
        }
        catch (Exception ex)
        {
            return Result<AgentsDbContext>.Failure(
                Error.Failure("Agents.DbContextCreationFailed", $"Falha ao criar AgentsDbContext: {ex.Message}"));
        }
    }
}
