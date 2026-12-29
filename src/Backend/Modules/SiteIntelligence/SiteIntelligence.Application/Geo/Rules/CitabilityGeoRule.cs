using System.Text.RegularExpressions;
using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Geo.Rules;

/// <summary>
/// Regras de citabilidade da página de oferta: definição, autoria, data e estatística.
/// </summary>
public sealed class CitabilityGeoRule
{
    private static readonly Regex PercentPattern = new(@"\d+(?:[.,]\d+)?\s*%", RegexOptions.Compiled);
    private static readonly string[] SourceHints = ["fonte", "source", "segundo", "ibge", "pesquisa"];

    /// <summary>
    /// Avalia citabilidade da página de oferta e datas de artigos na amostra.
    /// </summary>
    /// <param name="input">Snapshot, páginas extraídas e contexto.</param>
    /// <returns>Achados de citabilidade.</returns>
    public IReadOnlyList<SiteFinding> Evaluate(GeoRuleInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var findings = new List<SiteFinding>();
        var offer = GeoFindingEmitter.FindOfferPage(input);
        if (offer is not null)
        {
            EvaluateOfferDefinition(input, offer, findings);
            EvaluateAuthor(offer, findings);
            EvaluateUnsourcedStatistic(offer, findings);
        }

        foreach (var page in input.Pages.Where(GeoFindingEmitter.IsAuditable))
        {
            if (page.LooksLikeArticle && !page.HasVisibleDate)
            {
                GeoFindingEmitter.Add(
                    findings,
                    GeoFindingCodes.ArticleDateMissing,
                    SiteFindingSeverity.Medium,
                    page.Url,
                    "O conteúdo parece artigo e não declara data visível.",
                    "Exibir a data de publicação no artigo e, se houver, no JSON-LD datePublished.");
            }
        }

        return findings;
    }

    private static void EvaluateOfferDefinition(GeoRuleInput input, ExtractedHtmlPage offer, List<SiteFinding> findings)
    {
        if (string.IsNullOrWhiteSpace(input.Context.Offer))
        {
            return;
        }

        var tokens = SignificantTokens(input.Context.Offer);
        if (tokens.Count == 0)
        {
            return;
        }

        var head = offer.VisibleText.Length <= 500 ? offer.VisibleText : offer.VisibleText[..500];
        var normalizedHead = GeoFindingEmitter.Normalize(head);
        var hits = tokens.Count(token => normalizedHead.Contains(token, StringComparison.Ordinal));
        if (hits * 2 >= tokens.Count)
        {
            return;
        }

        GeoFindingEmitter.Add(
            findings,
            GeoFindingCodes.OfferDefinitionMissing,
            SiteFindingSeverity.High,
            offer.Url,
            "Os primeiros 500 caracteres visíveis não definem a oferta do dossiê.",
            "Declarar a oferta com clareza no início da página, em linguagem citável.");
    }

    private static void EvaluateAuthor(ExtractedHtmlPage offer, List<SiteFinding> findings)
    {
        if (offer.HasIdentifiableAuthor)
        {
            return;
        }

        GeoFindingEmitter.Add(
            findings,
            GeoFindingCodes.AuthorMissing,
            SiteFindingSeverity.Medium,
            offer.Url,
            "A página de oferta não identifica autor nem organização.",
            "Declarar autor, organização ou JSON-LD Organization/LocalBusiness na página de oferta.");
    }

    private static void EvaluateUnsourcedStatistic(ExtractedHtmlPage offer, List<SiteFinding> findings)
    {
        foreach (var block in offer.VisibleBlocks)
        {
            if (!PercentPattern.IsMatch(block))
            {
                continue;
            }

            var normalized = GeoFindingEmitter.Normalize(block);
            if (SourceHints.Any(hint => normalized.Contains(hint, StringComparison.Ordinal)))
            {
                continue;
            }

            GeoFindingEmitter.Add(
                findings,
                GeoFindingCodes.UnsourcedStatistic,
                SiteFindingSeverity.Low,
                offer.Url,
                "Há percentual sem fonte atribuída no mesmo bloco de texto.",
                "Citar a fonte da estatística no mesmo parágrafo ou bloco.");
            return;
        }
    }

    private static List<string> SignificantTokens(string offer)
    {
        return GeoFindingEmitter.Normalize(offer)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(token => token.Length >= 4)
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }
}
