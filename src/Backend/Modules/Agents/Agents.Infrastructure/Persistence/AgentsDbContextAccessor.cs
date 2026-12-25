using BuildingBlocks.Domain.Primitives;

namespace Agents.Infrastructure.Persistence;

/// <summary>
/// Reutiliza uma instância scoped de <see cref="AgentsDbContext"/> por requisição ou escopo de worker.
/// </summary>
public sealed class AgentsDbContextAccessor : IAsyncDisposable, IDisposable
{
    private readonly AgentsDbContextFactory _contextFactory;
    private AgentsDbContext? _dbContext;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AgentsDbContextAccessor"/>.
    /// </summary>
    /// <param name="contextFactory">Fábrica de contexto do módulo Agents.</param>
    public AgentsDbContextAccessor(AgentsDbContextFactory contextFactory)
    {
        _contextFactory = contextFactory ?? throw new ArgumentNullException(nameof(contextFactory));
    }

    /// <summary>
    /// Obtém o contexto do tenant corrente, criando-o na primeira chamada do escopo.
    /// </summary>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Contexto configurado ou falha de resolução.</returns>
    public async Task<Result<AgentsDbContext>> GetDbContextAsync(CancellationToken cancellationToken = default)
    {
        if (_dbContext is not null)
        {
            return Result<AgentsDbContext>.Success(_dbContext);
        }

        var result = await _contextFactory.CreateDbContextAsync(cancellationToken);
        if (result.IsFailure)
        {
            return result;
        }

        _dbContext = result.Value;
        return Result<AgentsDbContext>.Success(_dbContext);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _dbContext?.Dispose();
        _dbContext = null;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_dbContext is not null)
        {
            await _dbContext.DisposeAsync();
            _dbContext = null;
        }
    }
}
