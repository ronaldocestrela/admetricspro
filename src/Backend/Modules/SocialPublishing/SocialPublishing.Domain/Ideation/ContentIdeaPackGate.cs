using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Planning;

namespace SocialPublishing.Domain.Ideation;

/// <summary>
/// Valida o pacote proposto pelo agente de social media contra Brand Voice, intervalo e estratégia vigente.
/// </summary>
public static class ContentIdeaPackGate
{
    /// <summary>
    /// Aceita ou recusa um pacote de ideias.
    /// </summary>
    /// <param name="brandVoice">DNA de marca com pesos e termos proibidos.</param>
    /// <param name="dossierForbiddenTerms">Termos proibidos do dossiê vigente.</param>
    /// <param name="rangeStart">Data inicial inclusiva.</param>
    /// <param name="rangeEnd">Data final inclusiva.</param>
    /// <param name="postsPerWeek">Teto de ideias por semana ISO (1–7).</param>
    /// <param name="connectedPlatforms">Redes com conexão orgânica ativa.</param>
    /// <param name="strategyProposalId">Identificador da estratégia vigente.</param>
    /// <param name="allowedCitations">Chaves de citação aceitas da estratégia vigente.</param>
    /// <param name="proposal">Pacote proposto pelo agente.</param>
    /// <returns>Ideias aceitas ou <see cref="SocialErrors.IdeaPackInvalid"/>.</returns>
    public static Result<IReadOnlyList<ContentIdea>> Accept(
        BrandVoiceProfile brandVoice,
        IReadOnlyCollection<string> dossierForbiddenTerms,
        DateOnly rangeStart,
        DateOnly rangeEnd,
        int postsPerWeek,
        IReadOnlySet<OrganicPlatform> connectedPlatforms,
        Guid strategyProposalId,
        IReadOnlySet<string> allowedCitations,
        ContentIdeaPackProposal proposal)
    {
        ArgumentNullException.ThrowIfNull(brandVoice);
        ArgumentNullException.ThrowIfNull(proposal);

        if (rangeEnd < rangeStart
            || postsPerWeek is < 1 or > 7
            || strategyProposalId == Guid.Empty
            || proposal.Ideas.Count == 0)
        {
            return Result<IReadOnlyList<ContentIdea>>.Failure(
                rangeEnd < rangeStart ? SocialErrors.PlanRangeInvalid
                : postsPerWeek is < 1 or > 7 ? SocialErrors.PostsPerWeekInvalid
                : SocialErrors.IdeaPackInvalid);
        }

        var forbidden = brandVoice.ForbiddenTerms
            .Concat(dossierForbiddenTerms)
            .Where(term => !string.IsNullOrWhiteSpace(term))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var accepted = new List<ContentIdea>(proposal.Ideas.Count);
        foreach (var draft in proposal.Ideas)
        {
            if (draft.LocalDate < rangeStart || draft.LocalDate > rangeEnd)
            {
                return Result<IReadOnlyList<ContentIdea>>.Failure(SocialErrors.IdeaPackInvalid);
            }

            if (draft.StrategyProposalId != strategyProposalId
                || string.IsNullOrWhiteSpace(draft.StrategyCitation)
                || !allowedCitations.Contains(draft.StrategyCitation.Trim()))
            {
                return Result<IReadOnlyList<ContentIdea>>.Failure(SocialErrors.IdeaPackInvalid);
            }

            if (!connectedPlatforms.Contains(draft.Platform))
            {
                return Result<IReadOnlyList<ContentIdea>>.Failure(SocialErrors.IdeaPackInvalid);
            }

            var created = ContentIdea.Create(
                draft.LocalDate,
                draft.Platform,
                draft.Format,
                draft.Pillar,
                draft.Hook,
                draft.Angle,
                draft.Cta,
                draft.StrategyProposalId,
                draft.StrategyCitation,
                draft.VisualDirection,
                draft.Scenes,
                draft.Slides,
                forbidden);
            if (created.IsFailure)
            {
                return Result<IReadOnlyList<ContentIdea>>.Failure(
                    created.Error.Code == SocialErrors.FormatNotAllowedOnPlatform.Code
                        ? SocialErrors.IdeaPackInvalid
                        : created.Error);
            }

            accepted.Add(created.Value);
        }

        if (!ValidateWeeklyCap(accepted, rangeStart, rangeEnd, postsPerWeek)
            || !ValidatePillarCounts(accepted, brandVoice.PillarWeights)
            || HasConsecutiveSaleOnConsecutiveDays(accepted))
        {
            return Result<IReadOnlyList<ContentIdea>>.Failure(SocialErrors.IdeaPackInvalid);
        }

        return Result<IReadOnlyList<ContentIdea>>.Success(accepted);
    }

    /// <summary>
    /// Revalida as ideias ainda ativas de um pacote após revisão ou drop.
    /// </summary>
    /// <param name="brandVoice">DNA de marca com pesos e termos proibidos.</param>
    /// <param name="dossierForbiddenTerms">Termos proibidos do dossiê vigente.</param>
    /// <param name="rangeStart">Data inicial inclusiva.</param>
    /// <param name="rangeEnd">Data final inclusiva.</param>
    /// <param name="postsPerWeek">Teto semanal.</param>
    /// <param name="connectedPlatforms">Redes ativas.</param>
    /// <param name="strategyProposalId">Estratégia vigente.</param>
    /// <param name="allowedCitations">Citações aceitas.</param>
    /// <param name="ideas">Ideias não dropadas.</param>
    /// <returns>Sucesso ou <see cref="SocialErrors.IdeaPackInvalid"/>.</returns>
    public static Result ValidateRemaining(
        BrandVoiceProfile brandVoice,
        IReadOnlyCollection<string> dossierForbiddenTerms,
        DateOnly rangeStart,
        DateOnly rangeEnd,
        int postsPerWeek,
        IReadOnlySet<OrganicPlatform> connectedPlatforms,
        Guid strategyProposalId,
        IReadOnlySet<string> allowedCitations,
        IReadOnlyList<ContentIdea> ideas)
    {
        ArgumentNullException.ThrowIfNull(ideas);
        var proposal = new ContentIdeaPackProposal(
            ideas.Select(idea => new ContentIdeaProposal(
                idea.LocalDate,
                idea.Platform,
                idea.Format,
                idea.Pillar,
                idea.Hook,
                idea.Angle,
                idea.Cta,
                idea.StrategyProposalId,
                idea.StrategyCitation,
                idea.VisualDirection,
                idea.Scenes,
                idea.Slides)).ToList());

        var accepted = Accept(
            brandVoice,
            dossierForbiddenTerms,
            rangeStart,
            rangeEnd,
            postsPerWeek,
            connectedPlatforms,
            strategyProposalId,
            allowedCitations,
            proposal);

        return accepted.IsFailure ? Result.Failure(accepted.Error) : Result.Success();
    }

    private static bool ValidateWeeklyCap(
        IReadOnlyList<ContentIdea> ideas,
        DateOnly rangeStart,
        DateOnly rangeEnd,
        int postsPerWeek)
    {
        for (var weekMonday = GetWeekMonday(rangeStart); weekMonday <= rangeEnd; weekMonday = weekMonday.AddDays(7))
        {
            var count = ideas.Count(idea =>
            {
                if (idea.LocalDate < rangeStart || idea.LocalDate > rangeEnd)
                {
                    return false;
                }

                return GetWeekMonday(idea.LocalDate) == weekMonday;
            });

            if (count > postsPerWeek)
            {
                return false;
            }
        }

        return true;
    }

    private static bool ValidatePillarCounts(IReadOnlyList<ContentIdea> ideas, PillarWeights weights)
    {
        var expected = EditorialCalendarPlanner.ComputeExpectedPillarCounts(ideas.Count, weights);
        foreach (ContentPillar pillar in Enum.GetValues<ContentPillar>())
        {
            if (ideas.Count(idea => idea.Pillar == pillar) != expected[pillar])
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasConsecutiveSaleOnConsecutiveDays(IReadOnlyList<ContentIdea> ideas)
    {
        var saleDates = ideas
            .Where(idea => idea.Pillar == ContentPillar.Sale)
            .Select(idea => idea.LocalDate)
            .Distinct()
            .OrderBy(date => date)
            .ToList();

        for (var i = 0; i < saleDates.Count - 1; i++)
        {
            if (saleDates[i + 1].DayNumber - saleDates[i].DayNumber == 1)
            {
                return true;
            }
        }

        return false;
    }

    private static DateOnly GetWeekMonday(DateOnly date)
    {
        var daysSinceMonday = ((int)date.DayOfWeek + 6) % 7;
        return date.AddDays(-daysSinceMonday);
    }
}
