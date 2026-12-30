using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Domain;

namespace SocialPublishing.Application.Ideation.Commands.BindIdeaPackGenerationRun;

/// <summary>
/// Grava o <c>runId</c> no pedido de geração.
/// </summary>
public sealed class BindIdeaPackGenerationRunCommandHandler : ICommandHandler<BindIdeaPackGenerationRunCommand>
{
    private readonly IContentIdeaPackGenerationRepository _generations;
    private readonly ISocialPublishingUnitOfWork _unitOfWork;

    /// <summary>
    /// Inicializa o handler.
    /// </summary>
    /// <param name="generations">Repositório dos pedidos.</param>
    /// <param name="unitOfWork">Commit do schema social.</param>
    public BindIdeaPackGenerationRunCommandHandler(
        IContentIdeaPackGenerationRepository generations,
        ISocialPublishingUnitOfWork unitOfWork)
    {
        _generations = generations ?? throw new ArgumentNullException(nameof(generations));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
    }

    /// <inheritdoc />
    public async Task<Result> Handle(BindIdeaPackGenerationRunCommand request, CancellationToken cancellationToken)
    {
        var generation = await _generations.GetByIdAsync(request.GenerationId, cancellationToken);
        if (generation is null)
        {
            return Result.Failure(SocialErrors.IdeaPackNotFound);
        }

        var bound = generation.BindRun(request.RunId);
        if (bound.IsFailure)
        {
            return bound;
        }

        await _generations.UpdateAsync(generation, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);
        return Result.Success();
    }
}
