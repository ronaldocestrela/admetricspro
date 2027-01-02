using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Ideation.DTOs;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Ideation;

namespace SocialPublishing.Application.Ideation.Commands.DropContentIdea;

/// <summary>
/// Dropa a ideia e restaura o estado anterior se o gate recusar o restante.
/// </summary>
public sealed class DropContentIdeaCommandHandler : ICommandHandler<DropContentIdeaCommand, IdeaPackMutationDto>
{
    private readonly IContentIdeaPackRepository _packs;
    private readonly IContentIdeaPackReviewContext _reviewContext;
    private readonly ISocialPublishingUnitOfWork _unitOfWork;

    /// <summary>
    /// Inicializa o handler.
    /// </summary>
    public DropContentIdeaCommandHandler(
        IContentIdeaPackRepository packs,
        IContentIdeaPackReviewContext reviewContext,
        ISocialPublishingUnitOfWork unitOfWork)
    {
        _packs = packs ?? throw new ArgumentNullException(nameof(packs));
        _reviewContext = reviewContext ?? throw new ArgumentNullException(nameof(reviewContext));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
    }

    /// <inheritdoc />
    public async Task<Result<IdeaPackMutationDto>> Handle(
        DropContentIdeaCommand request,
        CancellationToken cancellationToken)
    {
        var pack = await _packs.GetByIdForUpdateAsync(request.PackId, cancellationToken);
        if (pack is null || pack.WorkspaceId != request.WorkspaceId)
        {
            return Result<IdeaPackMutationDto>.Failure(SocialErrors.IdeaPackNotFound);
        }

        var dropped = pack.DropIdea(request.IdeaId);
        if (dropped.IsFailure)
        {
            return Result<IdeaPackMutationDto>.Failure(dropped.Error);
        }

        var review = await _reviewContext.LoadAsync(pack.WorkspaceId, pack.StrategyProposalId, cancellationToken);
        if (review.IsFailure)
        {
            pack.RestoreIdea(request.IdeaId);
            return Result<IdeaPackMutationDto>.Failure(review.Error);
        }

        var gate = ContentIdeaPackGate.ValidateRemaining(
            review.Value.BrandVoice,
            review.Value.DossierForbiddenTerms,
            pack.RangeStart,
            pack.RangeEnd,
            pack.PostsPerWeek,
            review.Value.ConnectedPlatforms,
            pack.StrategyProposalId,
            review.Value.AllowedCitations,
            pack.ActiveIdeas);
        if (gate.IsFailure)
        {
            pack.RestoreIdea(request.IdeaId);
            return Result<IdeaPackMutationDto>.Failure(gate.Error);
        }

        await _packs.UpdateAsync(pack, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);
        return Result<IdeaPackMutationDto>.Success(new IdeaPackMutationDto(pack.Id, pack.Status));
    }
}
