using Agents.Application.Paid.DTOs;
using Agents.Domain.Paid;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;

namespace Agents.Application.Paid.Commands.UpsertPaidAutonomyPolicy;

/// <summary>
/// Grava a política de autonomia paga do workspace.
/// </summary>
/// <param name="WorkspaceId">Workspace dono.</param>
/// <param name="Mode">Modo pedido.</param>
/// <param name="BudgetFloorPercent">Piso percentual. Nulo usa 50.</param>
[RequireTenantPermission(TenantPermission.AgentsPaidPolicyWrite, WorkspaceIdProperty = nameof(WorkspaceId))]
public sealed record UpsertPaidAutonomyPolicyCommand(
    Guid WorkspaceId,
    PaidAutonomyMode Mode,
    decimal? BudgetFloorPercent) : ICommand<PaidAutonomyPolicyDto>;
