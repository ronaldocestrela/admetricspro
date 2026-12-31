using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Ideation.DTOs;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Ideation;

namespace SocialPublishing.Application.Ideation.Commands.ReviseContentIdea;

/// <summary>
/// Aplica a revisão da ideia e revalida o pacote.
/// </summary>
public sealed class ReviseContentIdeaCommandHandler : ICommandHandler<ReviseContentIdeaCommand, IdeaPackMutationDto>
{
    private readonly IContentIdeaPackRepository _packs;
    private readonly IContentIdeaPackReviewContext _reviewContext;
    private readonly ISocialPublishingUnitOfWork _unitOfWork;

    /// <summary>
    /// Inicializa o handler.
    /// </summary>
    public ReviseContentIdeaCommandHandler(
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
        ReviseContentIdeaCommand request,
        CancellationToken cancellationToken)
    {
        var pack = await _packs.GetByIdForUpdateAsync(request.PackId, cancellationToken);
        if (pack is null || pack.WorkspaceId != request.WorkspaceId)
        {
            return Result<IdeaPackMutationDto>.Failure(SocialErrors.IdeaPackNotFound);
        }

        var review = await _reviewContext.LoadAsync(pack.WorkspaceId, pack.StrategyProposalId, cancellationToken);
        if (review.IsFailure)
        {
            return Result<IdeaPackMutationDto>.Failure(review.Error);
        }

        var forbidden = review.Value.BrandVoice.ForbiddenTerms
            .Concat(review.Value.DossierForbiddenTerms)
            .ToArray();

        var current = pack.Ideas.FirstOrDefault(idea => idea.Id == request.IdeaId);
        if (current is null)
        {
            return Result<IdeaPackMutationDto>.Failure(SocialErrors.IdeaPackNotFound);
        }

        var previousHook = current.Hook;
        var previousAngle = current.Angle;
        var previousCta = current.Cta;
        var previousDirection = current.VisualDirection;
        var previousScenes = current.Scenes.ToList();
        var previousSlides = current.Slides.ToList();

        var revised = pack.ReviseIdea(
            request.IdeaId,
            request.Hook,
            request.Angle,
            request.Cta,
            request.VisualDirection,
            request.Scenes,
            request.Slides,
            forbidden);
        if (revised.IsFailure)
        {
            return Result<IdeaPackMutationDto>.Failure(revised.Error);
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
            pack.ReviseIdea(
                request.IdeaId,
                previousHook,
                previousAngle,
                previousCta,
                previousDirection,
                previousScenes,
                previousSlides,
                forbidden);
            return Result<IdeaPackMutationDto>.Failure(gate.Error);
        }

        await _packs.UpdateAsync(pack, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);
        return Result<IdeaPackMutationDto>.Success(new IdeaPackMutationDto(pack.Id, pack.Status));
    }
}
