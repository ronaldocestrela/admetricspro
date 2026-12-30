using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Seo.Rules;

/// <summary>
/// Regras de indexação: noindex na oferta, canonical e robots.txt na raiz.
/// </summary>
public sealed class IndexationSeoRule
{
    /// <summary>
    /// Avalia indexação sobre as páginas extraídas e o robots.txt do snapshot.
    /// </summary>
    /// <param name="input">Snapshot, páginas extraídas e contexto.</param>
    /// <returns>Achados de indexação. Lista vazia quando o site está limpo neste grupo.</returns>
    public IReadOnlyList<SiteFinding> Evaluate(SeoRuleInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var findings = new List<SiteFinding>();
        EvaluateOfferNoIndex(input, findings);
        EvaluateCanonical(input, findings);
        EvaluateRobotsRoot(input, findings);
        return findings;
    }

    private static void EvaluateOfferNoIndex(SeoRuleInput input, List<SiteFinding> findings)
    {
        var offer = input.Pages.FirstOrDefault(page =>
            SeoFindingEmitter.SameUrl(page.Url, input.Context.OfferPageUrl));
        if (offer is null || !offer.HasNoIndex)
        {
            return;
        }

        SeoFindingEmitter.Add(
            findings,
            SeoFindingCodes.OfferNoIndex,
            SiteFindingSeverity.High,
            offer.Url,
            "A página de oferta declara noindex em meta robots, googlebot ou X-Robots-Tag.",
            "Remover noindex da página de oferta se ela deve ser encontrada na busca.");
    }

    private static void EvaluateCanonical(SeoRuleInput input, List<SiteFinding> findings)
    {
        foreach (var page in input.Pages.Where(SeoFindingEmitter.IsAuditable))
        {
            if (string.IsNullOrWhiteSpace(page.CanonicalHref))
            {
                SeoFindingEmitter.Add(
                    findings,
                    SeoFindingCodes.CanonicalMissing,
                    SiteFindingSeverity.Medium,
                    page.Url,
                    "A página não declara link rel=canonical.",
                    "Incluir canonical absoluto apontando para a URL preferida no mesmo host.");
                continue;
            }

            if (!Uri.TryCreate(page.Url, UriKind.Absolute, out var pageUri)
                || !Uri.TryCreate(page.CanonicalHref, UriKind.Absolute, out var canonicalUri))
            {
                continue;
            }

            if (!string.Equals(pageUri.Host, canonicalUri.Host, StringComparison.OrdinalIgnoreCase))
            {
                SeoFindingEmitter.Add(
                    findings,
                    SeoFindingCodes.CanonicalOffHost,
                    SiteFindingSeverity.High,
                    page.Url,
                    $"O canonical aponta para outro host: {canonicalUri.Host}.",
                    "Apontar o canonical para uma URL do mesmo host.");
            }
        }
    }

    private static void EvaluateRobotsRoot(SeoRuleInput input, List<SiteFinding> findings)
    {
        var robots = input.Snapshot.RobotsTxt;
        if (string.IsNullOrWhiteSpace(robots))
        {
            return;
        }

        var blockedForStar = !RobotsTxtParser.IsAllowed(robots, "*", "/");
        var blockedForAgent = !RobotsTxtParser.IsAllowed(robots, SiteIntelligenceLimits.CrawlUserAgent, "/");
        if (!blockedForStar && !blockedForAgent)
        {
            return;
        }

        SeoFindingEmitter.Add(
            findings,
            SeoFindingCodes.RobotsBlocksRoot,
            SiteFindingSeverity.Critical,
            input.Snapshot.SeedUrl,
            "O robots.txt bloqueia o caminho / para * ou para AdMetricsProSiteAudit.",
            "Liberar a raiz no robots.txt se o site deve ser indexado.");
    }
}
