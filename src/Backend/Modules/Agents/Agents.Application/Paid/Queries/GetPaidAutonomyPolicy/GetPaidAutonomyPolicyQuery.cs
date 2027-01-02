using Agents.Application.Paid.DTOs;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;

namespace Agents.Application.Paid.Queries.GetPaidAutonomyPolicy;

/// <summary>
/// Lê a política de autonomia paga do workspace. Sem linha, devolve o padrão RecommendOnly.
/// </summary>
/// <param name="WorkspaceId">Workspace dono.</param>
[RequireTenantPermission(TenantPermission.AgentsRead, WorkspaceIdProperty = nameof(WorkspaceId))]
public sealed record GetPaidAutonomyPolicyQuery(Guid WorkspaceId) : IQuery<PaidAutonomyPolicyDto>;
