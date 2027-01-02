using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Abstractions;
using Tenants.Application.Workspaces.Queries.GetWorkspaceById;

namespace WebApi.Social;

/// <summary>
/// Lê no módulo Tenants se o portal do cliente é obrigatório.
/// </summary>
public sealed class WorkspaceClientApprovalPolicy : IWorkspaceClientApprovalPolicy
{
    private readonly ICommandBus _sender;

    /// <summary>
    /// Inicializa a política.
    /// </summary>
    /// <param name="sender">Barramento in-process.</param>
    public WorkspaceClientApprovalPolicy(ICommandBus sender)
    {
        _sender = sender ?? throw new ArgumentNullException(nameof(sender));
    }

    /// <inheritdoc />
    public async Task<Result<bool>> IsClientApprovalRequiredAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        var workspace = await _sender.SendAsync(new GetWorkspaceByIdQuery(workspaceId), cancellationToken);
        if (workspace.IsFailure)
        {
            return Result<bool>.Failure(workspace.Error);
        }

        return Result<bool>.Success(workspace.Value.ClientOrganicApprovalRequired);
    }
}
