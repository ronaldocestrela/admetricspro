using Agents.Application.Status.DTOs;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;

namespace Agents.Application.Status.Queries.GetAgentsModuleStatus;

/// <summary>
/// Consulta o resumo de execuções e aprovações pendentes do módulo Agents para um workspace.
/// </summary>
/// <param name="WorkspaceId">Identificador do workspace cliente.</param>
[RequireTenantPermission(TenantPermission.AgentsRead, WorkspaceIdProperty = nameof(WorkspaceId))]
public sealed record GetAgentsModuleStatusQuery(Guid WorkspaceId) : IQuery<AgentsModuleStatusDto>;
