using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;
using SiteIntelligence.Contracts.Reports;

namespace SiteIntelligence.Application.Reports.Queries.GetSiteReport;

/// <summary>
/// Lê um relatório de site no workspace informado.
/// </summary>
/// <param name="ReportId">Identificador do relatório.</param>
/// <param name="WorkspaceId">Workspace esperado. A carteira RBAC valida este identificador.</param>
[RequireTenantPermission(TenantPermission.AgentsRead, WorkspaceIdProperty = nameof(WorkspaceId))]
public sealed record GetSiteReportQuery(Guid ReportId, Guid WorkspaceId) : IQuery<SiteReportDto>;
