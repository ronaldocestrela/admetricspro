using Microsoft.EntityFrameworkCore;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Infrastructure.Persistence.Repositories;

/// <summary>
/// Implementação EF Core de <see cref="ISiteCrawlSnapshotRepository"/>.
/// </summary>
public sealed class SiteCrawlSnapshotRepository : ISiteCrawlSnapshotRepository
{
    private readonly SiteIntelligenceDbContextAccessor _contextAccessor;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="SiteCrawlSnapshotRepository"/>.
    /// </summary>
    /// <param name="contextAccessor">Acessor scoped do contexto siteintel.</param>
    public SiteCrawlSnapshotRepository(SiteIntelligenceDbContextAccessor contextAccessor)
    {
        _contextAccessor = contextAccessor ?? throw new ArgumentNullException(nameof(contextAccessor));
    }

    /// <inheritdoc />
    public async Task AddAsync(SiteCrawlSnapshotRecord record, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        await context.SiteCrawlSnapshots.AddAsync(record, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<SiteCrawlSnapshotRecord?> GetLatestByWorkspaceAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        return await context.SiteCrawlSnapshots
            .AsNoTracking()
            .Where(record => record.WorkspaceId == workspaceId)
            .OrderByDescending(record => record.CapturedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private async Task<SiteIntelligenceDbContext> RequireContextAsync(CancellationToken cancellationToken)
    {
        var contextResult = await _contextAccessor.GetDbContextAsync(cancellationToken);
        if (contextResult.IsFailure)
        {
            throw new InvalidOperationException(contextResult.Error.Code);
        }

        return contextResult.Value;
    }
}
