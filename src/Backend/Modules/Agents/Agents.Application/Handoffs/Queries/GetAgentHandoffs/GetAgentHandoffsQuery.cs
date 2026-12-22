using Agents.Application.Handoffs.DTOs;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;

namespace Agents.Application.Handoffs.Queries.GetAgentHandoffs;

/// <summary>
/// Lista os destinos de handoff elegíveis, bloqueados e stale de um workspace.
/// </summary>
/// <param name="WorkspaceId">Identificador do workspace. A carteira RBAC valida este identificador.</param>
[RequireTenantPermission(TenantPermission.AgentsRead, WorkspaceIdProperty = nameof(WorkspaceId))]
public sealed record GetAgentHandoffsQuery(Guid WorkspaceId) : IQuery<AgentHandoffsDto>;
