using BuildingBlocks.Domain.Primitives;

namespace SiteIntelligence.Infrastructure.Persistence;

/// <summary>
/// Reutiliza uma instância scoped de <see cref="SiteIntelligenceDbContext"/> por requisição ou escopo de worker.
/// </summary>
public sealed class SiteIntelligenceDbContextAccessor : IAsyncDisposable, IDisposable
{
    private readonly SiteIntelligenceDbContextFactory _contextFactory;
    private SiteIntelligenceDbContext? _dbContext;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="SiteIntelligenceDbContextAccessor"/>.
    /// </summary>
    /// <param name="contextFactory">Fábrica de contexto do módulo SiteIntelligence.</param>
    public SiteIntelligenceDbContextAccessor(SiteIntelligenceDbContextFactory contextFactory)
    {
        _contextFactory = contextFactory ?? throw new ArgumentNullException(nameof(contextFactory));
    }

    /// <summary>
    /// Obtém o contexto do tenant corrente, criando-o na primeira chamada do escopo.
    /// </summary>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Contexto configurado ou falha de resolução.</returns>
    public async Task<Result<SiteIntelligenceDbContext>> GetDbContextAsync(CancellationToken cancellationToken = default)
    {
        if (_dbContext is not null)
        {
            return Result<SiteIntelligenceDbContext>.Success(_dbContext);
        }

        var result = await _contextFactory.CreateDbContextAsync(cancellationToken);
        if (result.IsFailure)
        {
            return result;
        }

        _dbContext = result.Value;
        return Result<SiteIntelligenceDbContext>.Success(_dbContext);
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
