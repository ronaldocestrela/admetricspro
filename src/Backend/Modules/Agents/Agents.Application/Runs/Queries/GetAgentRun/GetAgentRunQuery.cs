using Agents.Application.Runs.DTOs;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;

namespace Agents.Application.Runs.Queries.GetAgentRun;

/// <summary>
/// Lê o snapshot de uma execução no workspace informado.
/// </summary>
/// <param name="RunId">Identificador da execução.</param>
/// <param name="WorkspaceId">Workspace esperado. A carteira RBAC valida este identificador.</param>
[RequireTenantPermission(TenantPermission.AgentsRead, WorkspaceIdProperty = nameof(WorkspaceId))]
public sealed record GetAgentRunQuery(Guid RunId, Guid WorkspaceId) : IQuery<AgentRunDto>;
