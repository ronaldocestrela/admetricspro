using Agents.Contracts.Strategy;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;

namespace Agents.Application.Strategy.Queries.GetCurrentStrategy;

/// <summary>
/// Lê a estratégia digital aprovada vigente de um workspace.
/// </summary>
/// <param name="WorkspaceId">Identificador do workspace. A carteira RBAC valida este identificador.</param>
[RequireTenantPermission(TenantPermission.AgentsRead, WorkspaceIdProperty = nameof(WorkspaceId))]
public sealed record GetCurrentStrategyQuery(Guid WorkspaceId) : IQuery<CurrentStrategyDto>;
