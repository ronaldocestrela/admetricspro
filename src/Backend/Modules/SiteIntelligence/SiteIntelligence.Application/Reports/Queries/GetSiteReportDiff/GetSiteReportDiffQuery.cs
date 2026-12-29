using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;
using SiteIntelligence.Contracts.Reports;

namespace SiteIntelligence.Application.Reports.Queries.GetSiteReportDiff;

/// <summary>
/// Compara os achados de dois relatórios do mesmo workspace.
/// </summary>
/// <param name="ReportId">Relatório atual.</param>
/// <param name="AgainstReportId">Relatório de referência. Vazio devolve <c>Site.ReportInvalid</c>.</param>
/// <param name="WorkspaceId">Workspace esperado. A carteira RBAC valida este identificador.</param>
[RequireTenantPermission(TenantPermission.AgentsRead, WorkspaceIdProperty = nameof(WorkspaceId))]
public sealed record GetSiteReportDiffQuery(
    Guid ReportId,
    Guid AgainstReportId,
    Guid WorkspaceId) : IQuery<SiteReportDiffDto>;
