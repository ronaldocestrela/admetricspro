using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Contracts.Reports;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Reports.Queries.GetSiteReportDiff;

/// <summary>
/// Manipulador da consulta <see cref="GetSiteReportDiffQuery"/>.
/// </summary>
public sealed class GetSiteReportDiffQueryHandler : IQueryHandler<GetSiteReportDiffQuery, SiteReportDiffDto>
{
    private readonly ISiteReportRepository _reports;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="GetSiteReportDiffQueryHandler"/>.
    /// </summary>
    /// <param name="reports">Repositório dos relatórios no banco do tenant.</param>
    public GetSiteReportDiffQueryHandler(ISiteReportRepository reports)
    {
        _reports = reports ?? throw new ArgumentNullException(nameof(reports));
    }

    /// <inheritdoc />
    public async Task<Result<SiteReportDiffDto>> Handle(
        GetSiteReportDiffQuery request,
        CancellationToken cancellationToken)
    {
        if (request.WorkspaceId == Guid.Empty)
        {
            return Result<SiteReportDiffDto>.Failure(SiteIntelligenceErrors.WorkspaceRequired);
        }

        if (request.ReportId == Guid.Empty)
        {
            return Result<SiteReportDiffDto>.Failure(SiteIntelligenceErrors.ReportNotFound);
        }

        if (request.AgainstReportId == Guid.Empty)
        {
            return Result<SiteReportDiffDto>.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        var current = await LoadVisibleAsync(request.ReportId, request.WorkspaceId, cancellationToken);
        if (current is null)
        {
            return Result<SiteReportDiffDto>.Failure(SiteIntelligenceErrors.ReportNotFound);
        }

        var against = await LoadVisibleAsync(request.AgainstReportId, request.WorkspaceId, cancellationToken);
        if (against is null)
        {
            return Result<SiteReportDiffDto>.Failure(SiteIntelligenceErrors.ReportNotFound);
        }

        var diff = SiteReportDiff.Compare(current, against);
        if (diff.IsFailure)
        {
            return Result<SiteReportDiffDto>.Failure(diff.Error);
        }

        return Result<SiteReportDiffDto>.Success(ToDto(diff.Value));
    }

    private async Task<SiteReport?> LoadVisibleAsync(
        Guid reportId,
        Guid workspaceId,
        CancellationToken cancellationToken)
    {
        var report = await _reports.GetByIdAsync(reportId, cancellationToken);
        if (report is null
            || report.WorkspaceId != workspaceId
            || report.Status == SiteReportStatus.Discarded)
        {
            return null;
        }

        return report;
    }

    private static SiteReportDiffDto ToDto(SiteReportDiff diff) =>
        new(
            diff.ReportId,
            diff.AgainstReportId,
            diff.WorkspaceId,
            diff.Kind.ToString(),
            [.. diff.Entered.Select(ToFindingDto)],
            [.. diff.Exited.Select(ToFindingDto)],
            [.. diff.SeverityChanged.Select(change => new SiteReportFindingSeverityChangeDto(
                change.Finding.Id,
                change.Finding.Code,
                change.Finding.Url,
                change.PreviousSeverity.ToString(),
                change.Finding.Severity.ToString(),
                change.Finding.Evidence,
                change.Finding.Recommendation))]);

    private static SiteFindingDto ToFindingDto(SiteFinding finding) =>
        new(
            finding.Id,
            finding.Code,
            finding.Severity.ToString(),
            finding.Url,
            finding.Evidence,
            finding.Recommendation);
}
