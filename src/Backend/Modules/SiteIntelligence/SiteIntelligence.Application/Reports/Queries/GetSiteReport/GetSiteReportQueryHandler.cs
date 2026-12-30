using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Contracts.Reports;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Reports.Queries.GetSiteReport;

/// <summary>
/// Manipulador da consulta <see cref="GetSiteReportQuery"/>.
/// </summary>
public sealed class GetSiteReportQueryHandler : IQueryHandler<GetSiteReportQuery, SiteReportDto>
{
    private readonly ISiteReportRepository _reports;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="GetSiteReportQueryHandler"/>.
    /// </summary>
    /// <param name="reports">Repositório dos relatórios no banco do tenant.</param>
    public GetSiteReportQueryHandler(ISiteReportRepository reports)
    {
        _reports = reports ?? throw new ArgumentNullException(nameof(reports));
    }

    /// <inheritdoc />
    public async Task<Result<SiteReportDto>> Handle(GetSiteReportQuery request, CancellationToken cancellationToken)
    {
        if (request.WorkspaceId == Guid.Empty)
        {
            return Result<SiteReportDto>.Failure(SiteIntelligenceErrors.WorkspaceRequired);
        }

        if (request.ReportId == Guid.Empty)
        {
            return Result<SiteReportDto>.Failure(SiteIntelligenceErrors.ReportNotFound);
        }

        var report = await _reports.GetByIdAsync(request.ReportId, cancellationToken);
        if (report is null
            || report.WorkspaceId != request.WorkspaceId
            || report.Status == SiteReportStatus.Discarded)
        {
            return Result<SiteReportDto>.Failure(SiteIntelligenceErrors.ReportNotFound);
        }

        return Result<SiteReportDto>.Success(SiteReportDtoMapper.ToDto(report));
    }
}
