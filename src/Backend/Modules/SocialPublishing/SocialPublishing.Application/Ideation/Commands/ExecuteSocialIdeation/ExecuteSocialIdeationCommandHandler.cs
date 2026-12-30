using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Ideation;

namespace SocialPublishing.Application.Ideation.Commands.ExecuteSocialIdeation;

/// <summary>
/// Orquestra o agente, a correção única e a persistência do pacote.
/// </summary>
public sealed class ExecuteSocialIdeationCommandHandler
    : ICommandHandler<ExecuteSocialIdeationCommand, SocialIdeationRunResult>
{
    private readonly IContentIdeaPackGenerationRepository _generations;
    private readonly IContentIdeaPackRepository _packs;
    private readonly ISocialIdeationAgent _agent;
    private readonly ISocialPublishingUnitOfWork _unitOfWork;

    /// <summary>
    /// Inicializa o handler.
    /// </summary>
    /// <param name="generations">Pedidos de geração.</param>
    /// <param name="packs">Pacotes persistidos.</param>
    /// <param name="agent">Porta do modelo.</param>
    /// <param name="unitOfWork">Commit do schema social.</param>
    public ExecuteSocialIdeationCommandHandler(
        IContentIdeaPackGenerationRepository generations,
        IContentIdeaPackRepository packs,
        ISocialIdeationAgent agent,
        ISocialPublishingUnitOfWork unitOfWork)
    {
        _generations = generations ?? throw new ArgumentNullException(nameof(generations));
        _packs = packs ?? throw new ArgumentNullException(nameof(packs));
        _agent = agent ?? throw new ArgumentNullException(nameof(agent));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
    }

    /// <inheritdoc />
    public async Task<Result<SocialIdeationRunResult>> Handle(
        ExecuteSocialIdeationCommand request,
        CancellationToken cancellationToken)
    {
        var generation = await _generations.GetByIdAsync(request.GenerationId, cancellationToken);
        if (generation is null || generation.WorkspaceId != request.WorkspaceId)
        {
            return Result<SocialIdeationRunResult>.Failure(SocialErrors.IdeaPackNotFound);
        }

        var existing = await _packs.GetByRunIdAsync(request.RunId, cancellationToken);
        if (existing is not null)
        {
            return Result<SocialIdeationRunResult>.Success(new SocialIdeationRunResult(existing.Id, 0));
        }

        var first = await TryAcceptAsync(request.Dossier, correctionHint: null, cancellationToken);
        var tokens = first.Tokens;
        if (first.Ideas.IsSuccess)
        {
            return await PersistAsync(generation, request, first.Ideas.Value, tokens, cancellationToken);
        }

        if (first.ProviderFailed)
        {
            return Result<SocialIdeationRunResult>.Failure(first.Ideas.Error);
        }

        var correction = await TryAcceptAsync(
            request.Dossier,
            $"{first.Ideas.Error.Code}: {first.Ideas.Error.Description}",
            cancellationToken);
        tokens += correction.Tokens;
        if (correction.Ideas.IsFailure)
        {
            return Result<SocialIdeationRunResult>.Failure(
                correction.ProviderFailed ? correction.Ideas.Error : SocialErrors.IdeaPackInvalid);
        }

        return await PersistAsync(generation, request, correction.Ideas.Value, tokens, cancellationToken);
    }

    private async Task<(Result<IReadOnlyList<ContentIdea>> Ideas, int Tokens, bool ProviderFailed)> TryAcceptAsync(
        SocialIdeationDossier dossier,
        string? correctionHint,
        CancellationToken cancellationToken)
    {
        var proposed = await _agent.ProposeAsync(dossier, correctionHint, cancellationToken);
        if (proposed.IsFailure)
        {
            return (Result<IReadOnlyList<ContentIdea>>.Failure(proposed.Error), 0, true);
        }

        var parsed = SocialIdeationProposalParser.Parse(proposed.Value.PayloadJson);
        if (parsed.IsFailure)
        {
            return (Result<IReadOnlyList<ContentIdea>>.Failure(parsed.Error), proposed.Value.LanguageTokens, false);
        }

        var gated = ContentIdeaPackGate.Accept(
            dossier.BrandVoice,
            dossier.DossierForbiddenTerms,
            dossier.RangeStart,
            dossier.RangeEnd,
            dossier.PostsPerWeek,
            dossier.ConnectedPlatforms.ToHashSet(),
            dossier.StrategyProposalId,
            dossier.AllowedCitations,
            parsed.Value);

        return (gated, proposed.Value.LanguageTokens, false);
    }

    private async Task<Result<SocialIdeationRunResult>> PersistAsync(
        ContentIdeaPackGeneration generation,
        ExecuteSocialIdeationCommand request,
        IReadOnlyList<ContentIdea> ideas,
        int tokens,
        CancellationToken cancellationToken)
    {
        var pack = ContentIdeaPack.CreateProposed(
            request.WorkspaceId,
            generation.Id,
            request.RunId,
            generation.StrategyProposalId,
            generation.RangeStart,
            generation.RangeEnd,
            generation.TimeZoneId,
            generation.PostsPerWeek,
            ideas);
        if (pack.IsFailure)
        {
            return Result<SocialIdeationRunResult>.Failure(pack.Error);
        }

        generation.BindPack(pack.Value.Id);
        await _packs.AddAsync(pack.Value, cancellationToken);
        await _generations.UpdateAsync(generation, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);
        return Result<SocialIdeationRunResult>.Success(new SocialIdeationRunResult(pack.Value.Id, tokens));
    }
}
