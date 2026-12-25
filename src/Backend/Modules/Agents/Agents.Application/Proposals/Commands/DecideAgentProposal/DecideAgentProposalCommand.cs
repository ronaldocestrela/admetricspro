using Agents.Application.Proposals.DTOs;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;

namespace Agents.Application.Proposals.Commands.DecideAgentProposal;

/// <summary>
/// Aprova ou recusa uma proposta pendente no workspace informado.
/// </summary>
/// <param name="ProposalId">Identificador da proposta.</param>
/// <param name="WorkspaceId">Workspace esperado. A carteira RBAC valida este identificador.</param>
/// <param name="Decision">Aprovar ou recusar.</param>
/// <param name="Comment">Comentário opcional na aprovação e obrigatório na recusa.</param>
[RequireTenantPermission(TenantPermission.AgentsProposalDecide, WorkspaceIdProperty = nameof(WorkspaceId))]
public sealed record DecideAgentProposalCommand(
    Guid ProposalId,
    Guid WorkspaceId,
    AgentProposalDecision Decision,
    string? Comment) : ICommand<AgentProposalDecisionDto>;
