using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Posts;

namespace SocialPublishing.Domain.Planning;

/// <summary>
/// Valida propostas do agente de planejamento e converte para <see cref="EditorialSlot"/> aceitos pelo domínio.
/// </summary>
public static class EditorialPlanProposalGate
{
    private const int LocalHour = 10;
    private const int LocalMinute = 0;
    private const int MaxRationaleLength = 2000;

    /// <summary>
    /// Limita o tamanho da justificativa persistida no agregado de plano.
    /// </summary>
    /// <param name="rationale">Texto bruto.</param>
    /// <returns>Texto truncado ou nulo.</returns>
    public static string? TruncateRationale(string? rationale)
    {
        if (string.IsNullOrWhiteSpace(rationale))
        {
            return null;
        }

        var trimmed = rationale.Trim();
        return trimmed.Length <= MaxRationaleLength
            ? trimmed
            : trimmed[..MaxRationaleLength];
    }

    /// <summary>
    /// Aceita ou rejeita uma proposta de cronograma segundo as mesmas regras de distribuição do planner determinístico.
    /// </summary>
    /// <param name="brandVoice">DNA de marca com pesos dos pilares.</param>
    /// <param name="rangeStart">Data inicial inclusiva.</param>
    /// <param name="rangeEnd">Data final inclusiva.</param>
    /// <param name="timeZoneId">Identificador IANA do fuso.</param>
    /// <param name="postsPerWeek">Máximo de posts por semana (1–7).</param>
    /// <param name="connectedPlatforms">Redes com conexão orgânica ativa no workspace.</param>
    /// <param name="proposal">Proposta do agente.</param>
    /// <returns>Slots normalizados ou <see cref="SocialErrors.PlanProposalRejected"/>.</returns>
    public static Result<IReadOnlyList<EditorialSlot>> Accept(
        BrandVoiceProfile brandVoice,
        DateOnly rangeStart,
        DateOnly rangeEnd,
        string timeZoneId,
        int postsPerWeek,
        IReadOnlySet<OrganicPlatform> connectedPlatforms,
        EditorialPlanProposal proposal)
    {
        if (rangeEnd < rangeStart)
        {
            return Result<IReadOnlyList<EditorialSlot>>.Failure(SocialErrors.PlanRangeInvalid);
        }

        if (postsPerWeek is < 1 or > 7)
        {
            return Result<IReadOnlyList<EditorialSlot>>.Failure(SocialErrors.PostsPerWeekInvalid);
        }

        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            return Result<IReadOnlyList<EditorialSlot>>.Failure(SocialErrors.TimeZoneInvalid);
        }

        TimeZoneInfo timeZone;
        try
        {
            timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId.Trim());
        }
        catch (TimeZoneNotFoundException)
        {
            return Result<IReadOnlyList<EditorialSlot>>.Failure(SocialErrors.TimeZoneInvalid);
        }
        catch (InvalidTimeZoneException)
        {
            return Result<IReadOnlyList<EditorialSlot>>.Failure(SocialErrors.TimeZoneInvalid);
        }

        if (proposal.Slots is null || proposal.Slots.Count == 0)
        {
            return Result<IReadOnlyList<EditorialSlot>>.Failure(SocialErrors.PlanProposalRejected);
        }

        foreach (var slot in proposal.Slots)
        {
            if (slot.LocalDate < rangeStart || slot.LocalDate > rangeEnd)
            {
                return Result<IReadOnlyList<EditorialSlot>>.Failure(SocialErrors.PlanProposalRejected);
            }

            if (!connectedPlatforms.Contains(slot.Platform))
            {
                return Result<IReadOnlyList<EditorialSlot>>.Failure(SocialErrors.PlanProposalRejected);
            }
        }

        if (!ValidateWeeklyCaps(proposal.Slots, rangeStart, rangeEnd, postsPerWeek))
        {
            return Result<IReadOnlyList<EditorialSlot>>.Failure(SocialErrors.PlanProposalRejected);
        }

        if (!ValidatePillarCounts(proposal.Slots, brandVoice.PillarWeights))
        {
            return Result<IReadOnlyList<EditorialSlot>>.Failure(SocialErrors.PlanProposalRejected);
        }

        if (HasConsecutiveSaleOnConsecutiveDays(proposal.Slots))
        {
            return Result<IReadOnlyList<EditorialSlot>>.Failure(SocialErrors.PlanProposalRejected);
        }

        var ordered = proposal.Slots
            .OrderBy(s => s.LocalDate)
            .ThenBy(s => s.Platform)
            .ToList();

        var slots = ordered
            .Select(s => new EditorialSlot(
                s.LocalDate,
                ToUtcInstant(s.LocalDate, timeZone),
                s.Pillar,
                s.Platform,
                s.Format))
            .ToList();

        return Result<IReadOnlyList<EditorialSlot>>.Success(slots);
    }

    private static bool ValidateWeeklyCaps(
        IReadOnlyList<EditorialPlanProposalSlot> slots,
        DateOnly rangeStart,
        DateOnly rangeEnd,
        int postsPerWeek)
    {
        for (var weekMonday = GetWeekMonday(rangeStart); weekMonday <= rangeEnd; weekMonday = weekMonday.AddDays(7))
        {
            var count = slots.Count(s =>
            {
                if (s.LocalDate < rangeStart || s.LocalDate > rangeEnd)
                {
                    return false;
                }

                var slotMonday = GetWeekMonday(s.LocalDate);
                return slotMonday == weekMonday;
            });

            if (count > postsPerWeek)
            {
                return false;
            }
        }

        return true;
    }

    private static bool ValidatePillarCounts(IReadOnlyList<EditorialPlanProposalSlot> slots, PillarWeights weights)
    {
        var expected = EditorialCalendarPlanner.ComputeExpectedPillarCounts(slots.Count, weights);
        foreach (ContentPillar pillar in Enum.GetValues<ContentPillar>())
        {
            var actual = slots.Count(s => s.Pillar == pillar);
            if (actual != expected[pillar])
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasConsecutiveSaleOnConsecutiveDays(IReadOnlyList<EditorialPlanProposalSlot> slots)
    {
        var saleDates = slots
            .Where(s => s.Pillar == ContentPillar.Sale)
            .Select(s => s.LocalDate)
            .Distinct()
            .OrderBy(d => d)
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

    private static DateTime ToUtcInstant(DateOnly localDate, TimeZoneInfo timeZone)
    {
        var local = new DateTime(localDate.Year, localDate.Month, localDate.Day, LocalHour, LocalMinute, 0, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(local, timeZone);
    }
}