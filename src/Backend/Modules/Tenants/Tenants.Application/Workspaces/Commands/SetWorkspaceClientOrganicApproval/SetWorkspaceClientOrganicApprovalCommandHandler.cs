using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using Tenants.Application.Persistence;
using Tenants.Application.Workspaces.Repositories;

namespace Tenants.Application.Workspaces.Commands.SetWorkspaceClientOrganicApproval;

/// <summary>
/// Persiste o contrato de aprovação orgânica do workspace.
/// </summary>
public sealed class SetWorkspaceClientOrganicApprovalCommandHandler
    : ICommandHandler<SetWorkspaceClientOrganicApprovalCommand>
{
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly ITenantUnitOfWork _unitOfWork;

    /// <summary>
    /// Inicializa o handler.
    /// </summary>
    /// <param name="workspaceRepository">Repositório de workspaces.</param>
    /// <param name="unitOfWork">Unidade de trabalho do tenant.</param>
    public SetWorkspaceClientOrganicApprovalCommandHandler(
        IWorkspaceRepository workspaceRepository,
        ITenantUnitOfWork unitOfWork)
    {
        _workspaceRepository = workspaceRepository ?? throw new ArgumentNullException(nameof(workspaceRepository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
    }

    /// <inheritdoc />
    public async Task<Result> Handle(
        SetWorkspaceClientOrganicApprovalCommand request,
        CancellationToken cancellationToken)
    {
        var workspace = await _workspaceRepository.GetByIdAsync(request.WorkspaceId, cancellationToken);
        if (workspace is null)
        {
            return Result.Failure(
                Error.NotFound("Workspace.NotFound", $"Workspace com identificador '{request.WorkspaceId}' não encontrado."));
        }

        var updated = workspace.SetClientOrganicApprovalRequired(request.Required);
        if (updated.IsFailure)
        {
            return updated;
        }

        _workspaceRepository.Update(workspace);
        await _unitOfWork.CommitAsync(cancellationToken);
        return Result.Success();
    }
}
