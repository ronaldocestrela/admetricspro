using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;

namespace SiteIntelligence.Application.Reports.Queries.GetSiteReportPdf;

/// <summary>
/// Lê o PDF do relatório de site no workspace informado.
/// </summary>
/// <param name="ReportId">Identificador do relatório.</param>
/// <param name="WorkspaceId">Workspace esperado. A carteira RBAC valida este identificador.</param>
[RequireTenantPermission(TenantPermission.AgentsRead, WorkspaceIdProperty = nameof(WorkspaceId))]
public sealed record GetSiteReportPdfQuery(Guid ReportId, Guid WorkspaceId) : IQuery<byte[]>;
