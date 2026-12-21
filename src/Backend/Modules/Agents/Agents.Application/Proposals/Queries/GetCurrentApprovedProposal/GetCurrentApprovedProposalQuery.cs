using Agents.Application.Proposals.DTOs;
using Agents.Domain.Runs;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;

namespace Agents.Application.Proposals.Queries.GetCurrentApprovedProposal;

/// <summary>
/// Lê a proposta aprovada vigente de um workspace e kind.
/// </summary>
/// <param name="WorkspaceId">Identificador do workspace. A carteira RBAC valida este identificador.</param>
/// <param name="AgentKind">Tipo de agente cuja vigente será lida.</param>
[RequireTenantPermission(TenantPermission.AgentsRead, WorkspaceIdProperty = nameof(WorkspaceId))]
public sealed record GetCurrentApprovedProposalQuery(Guid WorkspaceId, AgentKind AgentKind)
    : IQuery<CurrentApprovedProposalDto>;
