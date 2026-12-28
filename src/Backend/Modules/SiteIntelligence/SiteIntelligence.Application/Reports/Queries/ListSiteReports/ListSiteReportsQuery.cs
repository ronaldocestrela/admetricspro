using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;
using SiteIntelligence.Contracts.Reports;

namespace SiteIntelligence.Application.Reports.Queries.ListSiteReports;

/// <summary>
/// Lista os relatórios de um workspace e kind, do mais recente para o mais antigo.
/// </summary>
/// <param name="WorkspaceId">Workspace esperado. A carteira RBAC valida este identificador.</param>
/// <param name="Kind">Nome do enum <c>SiteReportKind</c>, sem ignorar maiúsculas.</param>
[RequireTenantPermission(TenantPermission.AgentsRead, WorkspaceIdProperty = nameof(WorkspaceId))]
public sealed record ListSiteReportsQuery(Guid WorkspaceId, string Kind) : IQuery<IReadOnlyList<SiteReportDto>>;
