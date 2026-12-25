using Agents.Application.Runs.DTOs;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;

namespace Agents.Application.Runs.Queries.ListAgentRuns;

/// <summary>
/// Lista as execuções de um workspace, da mais recente para a mais antiga.
/// </summary>
/// <param name="WorkspaceId">Identificador do workspace. A carteira RBAC valida este identificador.</param>
[RequireTenantPermission(TenantPermission.AgentsRead, WorkspaceIdProperty = nameof(WorkspaceId))]
public sealed record ListAgentRunsQuery(Guid WorkspaceId) : IQuery<IReadOnlyList<AgentRunDto>>;
