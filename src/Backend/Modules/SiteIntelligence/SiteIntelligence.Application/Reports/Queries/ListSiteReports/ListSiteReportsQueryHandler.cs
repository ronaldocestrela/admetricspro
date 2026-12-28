using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Contracts.Reports;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Reports.Queries.ListSiteReports;

/// <summary>
/// Manipulador da consulta <see cref="ListSiteReportsQuery"/>.
/// </summary>
public sealed class ListSiteReportsQueryHandler
    : IQueryHandler<ListSiteReportsQuery, IReadOnlyList<SiteReportDto>>
{
    private readonly ISiteReportRepository _reports;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="ListSiteReportsQueryHandler"/>.
    /// </summary>
    /// <param name="reports">Repositório dos relatórios no banco do tenant.</param>
    public ListSiteReportsQueryHandler(ISiteReportRepository reports)
    {
        _reports = reports ?? throw new ArgumentNullException(nameof(reports));
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<SiteReportDto>>> Handle(
        ListSiteReportsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.WorkspaceId == Guid.Empty)
        {
            return Result<IReadOnlyList<SiteReportDto>>.Failure(SiteIntelligenceErrors.WorkspaceRequired);
        }

        if (string.IsNullOrWhiteSpace(request.Kind)
            || !Enum.TryParse(request.Kind, ignoreCase: false, out SiteReportKind kind)
            || !Enum.IsDefined(kind))
        {
            return Result<IReadOnlyList<SiteReportDto>>.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        var listed = await _reports.ListByWorkspaceAndKindAsync(request.WorkspaceId, kind, cancellationToken);
        IReadOnlyList<SiteReportDto> reports = listed
            .Where(report => report.Status != SiteReportStatus.Discarded)
            .OrderByDescending(report => report.CreatedAtUtc)
            .ThenByDescending(report => report.Id)
            .Select(SiteReportDtoMapper.ToDto)
            .ToList();

        return Result<IReadOnlyList<SiteReportDto>>.Success(reports);
    }
}
