using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Ideation.DTOs;
using SocialPublishing.Domain;

namespace SocialPublishing.Application.Ideation.Commands.DecideIdeaPack;

/// <summary>
/// Aplica a decisão no agregado. A rota autenticada só chega aqui quando o portal foi dispensado.
/// </summary>
public sealed class DecideIdeaPackCommandHandler : ICommandHandler<DecideIdeaPackCommand, IdeaPackMutationDto>
{
    private readonly IContentIdeaPackRepository _packs;
    private readonly IWorkspaceClientApprovalPolicy _approvalPolicy;
    private readonly ISocialPublishingUnitOfWork _unitOfWork;

    /// <summary>
    /// Inicializa o handler.
    /// </summary>
    public DecideIdeaPackCommandHandler(
        IContentIdeaPackRepository packs,
        IWorkspaceClientApprovalPolicy approvalPolicy,
        ISocialPublishingUnitOfWork unitOfWork)
    {
        _packs = packs ?? throw new ArgumentNullException(nameof(packs));
        _approvalPolicy = approvalPolicy ?? throw new ArgumentNullException(nameof(approvalPolicy));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
    }

    /// <inheritdoc />
    public async Task<Result<IdeaPackMutationDto>> Handle(
        DecideIdeaPackCommand request,
        CancellationToken cancellationToken)
    {
        if (!request.FromPublicPortal)
        {
            var required = await _approvalPolicy.IsClientApprovalRequiredAsync(request.WorkspaceId, cancellationToken);
            if (required.IsFailure)
            {
                return Result<IdeaPackMutationDto>.Failure(required.Error);
            }

            if (required.Value)
            {
                return Result<IdeaPackMutationDto>.Failure(
                    Error.Forbidden("Auth.Forbidden", "A decisão deste pacote exige o portal do cliente."));
            }
        }

        var pack = await _packs.GetByIdForUpdateAsync(request.PackId, cancellationToken);
        if (pack is null || pack.WorkspaceId != request.WorkspaceId)
        {
            return Result<IdeaPackMutationDto>.Failure(SocialErrors.IdeaPackNotFound);
        }

        var transition = request.Decision switch
        {
            IdeaPackDecision.Approve => pack.Approve(),
            IdeaPackDecision.Reject => pack.Reject(request.Comment),
            IdeaPackDecision.RequestChanges => pack.RequestChanges(request.Comment),
            _ => Result.Failure(SocialErrors.InvalidTransition),
        };
        if (transition.IsFailure)
        {
            return Result<IdeaPackMutationDto>.Failure(transition.Error);
        }

        await _packs.UpdateAsync(pack, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);
        return Result<IdeaPackMutationDto>.Success(new IdeaPackMutationDto(pack.Id, pack.Status));
    }
}
