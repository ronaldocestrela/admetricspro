using BuildingBlocks.Domain.Primitives;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Reports;

/// <summary>
/// Store de aplicação sobre o repositório e o commit do schema siteintel.
/// </summary>
public sealed class SiteReportStore : ISiteReportStore
{
    private readonly ISiteReportRepository _reports;
    private readonly ISiteIntelligenceUnitOfWork _unitOfWork;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="SiteReportStore"/>.
    /// </summary>
    /// <param name="reports">Repositório dos relatórios.</param>
    /// <param name="unitOfWork">Commit do schema siteintel.</param>
    public SiteReportStore(ISiteReportRepository reports, ISiteIntelligenceUnitOfWork unitOfWork)
    {
        _reports = reports ?? throw new ArgumentNullException(nameof(reports));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
    }

    /// <inheritdoc />
    public async Task<Result<Guid>> RecordAsync(
        Guid workspaceId,
        SiteReportKind kind,
        Guid runId,
        CancellationToken cancellationToken = default)
    {
        var existing = await _reports.GetByRunIdAsync(runId, cancellationToken);
        if (existing is not null)
        {
            return Result<Guid>.Success(existing.Id);
        }

        var created = SiteReport.Create(
            workspaceId,
            kind,
            runId,
            pagesCrawled: 0,
            crawlRan: false,
            findings: []);
        if (created.IsFailure)
        {
            return Result<Guid>.Failure(created.Error);
        }

        await _reports.AddAsync(created.Value, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);
        return Result<Guid>.Success(created.Value.Id);
    }

    /// <inheritdoc />
    public async Task<Result<SiteReport>> RecordCrawledSeoAsync(
        Guid workspaceId,
        Guid runId,
        int pagesCrawled,
        IReadOnlyList<SiteFinding> findings,
        SiteSpeedStatus speedStatus,
        SiteSpeedNotMeasuredReason speedReason,
        double? lcpMilliseconds,
        double? inpMilliseconds,
        double? cls,
        string? summary = null,
        IReadOnlyList<SiteReportAction>? actions = null,
        bool summaryUnavailable = false,
        int synthesisLanguageTokens = 0,
        CancellationToken cancellationToken = default)
    {
        var existing = await _reports.GetByRunIdAsync(runId, cancellationToken);
        if (existing is not null)
        {
            return Result<SiteReport>.Success(existing);
        }

        var created = SiteReport.Create(
            workspaceId,
            SiteReportKind.Seo,
            runId,
            pagesCrawled,
            crawlRan: true,
            findings,
            speedStatus,
            speedReason,
            lcpMilliseconds,
            inpMilliseconds,
            cls);
        if (created.IsFailure)
        {
            return created;
        }

        if (summaryUnavailable)
        {
            var unavailable = created.Value.MarkSummaryUnavailable(synthesisLanguageTokens);
            if (unavailable.IsFailure)
            {
                return Result<SiteReport>.Failure(unavailable.Error);
            }
        }
        else if (!string.IsNullOrWhiteSpace(summary))
        {
            var applied = created.Value.ApplySynthesis(summary, actions, synthesisLanguageTokens);
            if (applied.IsFailure)
            {
                return Result<SiteReport>.Failure(applied.Error);
            }
        }

        await _reports.AddAsync(created.Value, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);
        return created;
    }

    /// <inheritdoc />
    public async Task<Result<SiteReport>> RecordCrawledGeoAsync(
        Guid workspaceId,
        Guid runId,
        int pagesCrawled,
        IReadOnlyList<SiteFinding> findings,
        string? summary = null,
        IReadOnlyList<SiteReportAction>? actions = null,
        bool summaryUnavailable = false,
        int synthesisLanguageTokens = 0,
        CancellationToken cancellationToken = default)
    {
        var existing = await _reports.GetByRunIdAsync(runId, cancellationToken);
        if (existing is not null)
        {
            return Result<SiteReport>.Success(existing);
        }

        var created = SiteReport.Create(
            workspaceId,
            SiteReportKind.Geo,
            runId,
            pagesCrawled,
            crawlRan: true,
            findings);
        if (created.IsFailure)
        {
            return created;
        }

        if (summaryUnavailable)
        {
            var unavailable = created.Value.MarkSummaryUnavailable(synthesisLanguageTokens);
            if (unavailable.IsFailure)
            {
                return Result<SiteReport>.Failure(unavailable.Error);
            }
        }
        else if (!string.IsNullOrWhiteSpace(summary))
        {
            var applied = created.Value.ApplySynthesis(summary, actions, synthesisLanguageTokens);
            if (applied.IsFailure)
            {
                return Result<SiteReport>.Failure(applied.Error);
            }
        }

        await _reports.AddAsync(created.Value, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);
        return created;
    }

    /// <inheritdoc />
    public Task<SiteReport?> GetByRunIdAsync(Guid runId, CancellationToken cancellationToken = default) =>
        _reports.GetByRunIdAsync(runId, cancellationToken);

    /// <inheritdoc />
    public async Task<Result> DiscardAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        var report = await _reports.GetByRunIdForUpdateAsync(runId, cancellationToken);
        if (report is null)
        {
            return Result.Failure(SiteIntelligenceErrors.ReportNotFound);
        }

        var discarded = report.MarkDiscarded();
        if (discarded.IsFailure)
        {
            return discarded;
        }

        await _reports.UpdateAsync(report, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);
        return Result.Success();
    }
}
