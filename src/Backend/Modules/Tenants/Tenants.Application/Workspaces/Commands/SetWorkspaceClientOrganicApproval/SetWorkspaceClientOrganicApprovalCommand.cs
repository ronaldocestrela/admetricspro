using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Tenants;
using Tenants.Application.Rbac.Attributes;

namespace Tenants.Application.Workspaces.Commands.SetWorkspaceClientOrganicApproval;

/// <summary>
/// Define se o workspace exige o portal do cliente para decidir pacotes de ideias.
/// </summary>
/// <param name="WorkspaceId">Workspace alvo.</param>
/// <param name="Required"><c>true</c> para exigir o portal.</param>
[RequireTenantPermission(TenantPermission.ManageWorkspaces, WorkspaceIdProperty = nameof(WorkspaceId))]
public sealed record SetWorkspaceClientOrganicApprovalCommand(
    Guid WorkspaceId,
    bool Required) : ICommand;
