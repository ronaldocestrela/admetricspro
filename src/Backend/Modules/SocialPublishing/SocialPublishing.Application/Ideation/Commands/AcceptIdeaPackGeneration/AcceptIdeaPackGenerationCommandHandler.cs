using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Ideation.DTOs;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Ideation;

namespace SocialPublishing.Application.Ideation.Commands.AcceptIdeaPackGeneration;

/// <summary>
/// Persiste o pedido de geração depois de exigir Brand Voice e estratégia vigente.
/// </summary>
public sealed class AcceptIdeaPackGenerationCommandHandler
    : ICommandHandler<AcceptIdeaPackGenerationCommand, AcceptedIdeaPackGenerationDto>
{
    private readonly IBrandVoiceRepository _brandVoices;
    private readonly IContentIdeaPackGenerationRepository _generations;
    private readonly ISocialPublishingUnitOfWork _unitOfWork;

    /// <summary>
    /// Inicializa o handler.
    /// </summary>
    /// <param name="brandVoices">Repositório do DNA de marca.</param>
    /// <param name="generations">Repositório dos pedidos de geração.</param>
    /// <param name="unitOfWork">Commit do schema social.</param>
    public AcceptIdeaPackGenerationCommandHandler(
        IBrandVoiceRepository brandVoices,
        IContentIdeaPackGenerationRepository generations,
        ISocialPublishingUnitOfWork unitOfWork)
    {
        _brandVoices = brandVoices ?? throw new ArgumentNullException(nameof(brandVoices));
        _generations = generations ?? throw new ArgumentNullException(nameof(generations));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
    }

    /// <inheritdoc />
    public async Task<Result<AcceptedIdeaPackGenerationDto>> Handle(
        AcceptIdeaPackGenerationCommand request,
        CancellationToken cancellationToken)
    {
        if (request.WorkspaceId == Guid.Empty)
        {
            return Result<AcceptedIdeaPackGenerationDto>.Failure(SocialErrors.WorkspaceRequired);
        }

        if (request.StrategyProposalId == Guid.Empty)
        {
            return Result<AcceptedIdeaPackGenerationDto>.Failure(SocialErrors.StrategyRequired);
        }

        var brandVoice = await _brandVoices.GetByWorkspaceAsync(request.WorkspaceId, cancellationToken);
        if (brandVoice is null)
        {
            return Result<AcceptedIdeaPackGenerationDto>.Failure(SocialErrors.BrandVoiceNotFound);
        }

        var created = ContentIdeaPackGeneration.Create(
            request.WorkspaceId,
            request.RangeStart,
            request.RangeEnd,
            request.TimeZoneId,
            request.PostsPerWeek,
            request.StrategyProposalId);
        if (created.IsFailure)
        {
            return Result<AcceptedIdeaPackGenerationDto>.Failure(created.Error);
        }

        await _generations.AddAsync(created.Value, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);
        return Result<AcceptedIdeaPackGenerationDto>.Success(new AcceptedIdeaPackGenerationDto(created.Value.Id));
    }
}
