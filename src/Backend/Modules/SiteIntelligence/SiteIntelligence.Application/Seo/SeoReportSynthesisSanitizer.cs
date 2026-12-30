using BuildingBlocks.Domain.Primitives;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Seo;

/// <summary>
/// Filtra a síntese: descarta código inventado e nível desconhecido. Não cria achado.
/// </summary>
public static class SeoReportSynthesisSanitizer
{
    /// <summary>
    /// Sanitiza o rascunho contra os códigos de achado já calculados.
    /// </summary>
    /// <param name="draft">JSON mapeado pelo adaptador.</param>
    /// <param name="findingCodes">Códigos presentes no relatório.</param>
    /// <returns>A síntese válida ou <see cref="SiteIntelligenceErrors.SummaryUnavailable"/>.</returns>
    public static Result<SeoReportSynthesis> Sanitize(
        SeoReportSynthesisDraft draft,
        IReadOnlyCollection<string> findingCodes)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(findingCodes);

        var summary = draft.Summary?.Trim() ?? string.Empty;
        if (summary.Length == 0 || summary.Length > SiteIntelligenceLimits.MaxSummaryLength)
        {
            return Result<SeoReportSynthesis>.Failure(SiteIntelligenceErrors.SummaryUnavailable);
        }

        var allowed = findingCodes
            .Where(code => !string.IsNullOrWhiteSpace(code))
            .ToHashSet(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var actions = new List<SiteReportAction>();

        foreach (var item in draft.Actions ?? [])
        {
            if (item is null)
            {
                continue;
            }

            var code = item.FindingCode?.Trim() ?? string.Empty;
            if (!allowed.Contains(code) || !seen.Add(code))
            {
                continue;
            }

            if (!TryParseLevel(item.Effort, out var effort) || !TryParseLevel(item.Impact, out var impact))
            {
                seen.Remove(code);
                continue;
            }

            var created = SiteReportAction.Create(code, effort, impact);
            if (created.IsFailure)
            {
                seen.Remove(code);
                continue;
            }

            actions.Add(created.Value);
        }

        var tokens = draft.LanguageTokens < 0
            ? 0
            : Math.Min(draft.LanguageTokens, SiteIntelligenceLimits.MaxSynthesisLanguageTokens);

        return Result<SeoReportSynthesis>.Success(new SeoReportSynthesis(summary, actions, tokens));
    }

    private static bool TryParseLevel(string? value, out SiteReportActionLevel level)
    {
        level = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        return Enum.TryParse(value.Trim(), ignoreCase: true, out level) && Enum.IsDefined(level);
    }
}
