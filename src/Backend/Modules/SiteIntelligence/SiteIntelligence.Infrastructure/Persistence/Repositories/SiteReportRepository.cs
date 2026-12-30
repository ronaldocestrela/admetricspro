using Microsoft.EntityFrameworkCore;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Infrastructure.Persistence.Repositories;

/// <summary>
/// Implementação EF Core de <see cref="ISiteReportRepository"/>.
/// </summary>
public sealed class SiteReportRepository : ISiteReportRepository
{
    private readonly SiteIntelligenceDbContextAccessor _contextAccessor;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="SiteReportRepository"/>.
    /// </summary>
    /// <param name="contextAccessor">Acessor scoped do contexto siteintel.</param>
    public SiteReportRepository(SiteIntelligenceDbContextAccessor contextAccessor)
    {
        _contextAccessor = contextAccessor ?? throw new ArgumentNullException(nameof(contextAccessor));
    }

    /// <inheritdoc />
    public async Task<SiteReport?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        return await context.SiteReports
            .AsNoTracking()
            .Include(report => report.Findings)
            .Include(report => report.Actions)
            .FirstOrDefaultAsync(report => report.Id == id, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<SiteReport?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        return await context.SiteReports
            .Include(report => report.Findings)
            .Include(report => report.Actions)
            .FirstOrDefaultAsync(report => report.Id == id, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<SiteReport?> GetByRunIdAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        return await context.SiteReports
            .AsNoTracking()
            .Include(report => report.Findings)
            .Include(report => report.Actions)
            .FirstOrDefaultAsync(report => report.RunId == runId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<SiteReport?> GetByRunIdForUpdateAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        return await context.SiteReports
            .Include(report => report.Findings)
            .Include(report => report.Actions)
            .FirstOrDefaultAsync(report => report.RunId == runId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task AddAsync(SiteReport report, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        await context.SiteReports.AddAsync(report, cancellationToken);
    }

    /// <inheritdoc />
    public async Task UpdateAsync(SiteReport report, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        context.SiteReports.Update(report);
        await Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SiteReport>> ListByWorkspaceAndKindAsync(
        Guid workspaceId,
        SiteReportKind kind,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        return await context.SiteReports
            .AsNoTracking()
            .Include(report => report.Findings)
            .Include(report => report.Actions)
            .Where(report =>
                report.WorkspaceId == workspaceId
                && report.Kind == kind
                && report.Status != SiteReportStatus.Discarded)
            .ToListAsync(cancellationToken);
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
