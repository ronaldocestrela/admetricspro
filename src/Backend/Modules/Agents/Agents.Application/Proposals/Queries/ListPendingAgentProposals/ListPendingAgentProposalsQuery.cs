using Agents.Application.Proposals.DTOs;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;

namespace Agents.Application.Proposals.Queries.ListPendingAgentProposals;

/// <summary>
/// Lista as propostas pendentes de aprovação de um workspace.
/// </summary>
/// <param name="WorkspaceId">Identificador do workspace. A carteira RBAC valida este identificador.</param>
[RequireTenantPermission(TenantPermission.AgentsRead, WorkspaceIdProperty = nameof(WorkspaceId))]
public sealed record ListPendingAgentProposalsQuery(Guid WorkspaceId) : IQuery<IReadOnlyList<PendingAgentProposalDto>>;
