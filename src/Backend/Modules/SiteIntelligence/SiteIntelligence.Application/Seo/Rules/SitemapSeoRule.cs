using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Seo.Rules;

/// <summary>
/// Regras de sitemap: ausência, URL de outro host e URL da amostra com erro HTTP.
/// </summary>
public sealed class SitemapSeoRule
{
    /// <summary>
    /// Avalia o sitemap.xml do snapshot contra o host da semente e os status coletados.
    /// </summary>
    /// <param name="input">Snapshot, páginas extraídas e contexto.</param>
    /// <returns>Achados de sitemap.</returns>
    public IReadOnlyList<SiteFinding> Evaluate(SeoRuleInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var findings = new List<SiteFinding>();
        if (string.IsNullOrWhiteSpace(input.Snapshot.SitemapXml))
        {
            SeoFindingEmitter.Add(
                findings,
                SeoFindingCodes.SitemapMissing,
                SiteFindingSeverity.Medium,
                input.Snapshot.SeedUrl,
                "O sitemap.xml não foi obtido com sucesso.",
                "Publicar sitemap.xml no mesmo host com as URLs canônicas.");
            return findings;
        }

        if (!Uri.TryCreate(input.Snapshot.SeedUrl, UriKind.Absolute, out var seed))
        {
            return findings;
        }

        foreach (var offHost in SitemapXmlParser.ParseOffHost(input.Snapshot.SitemapXml, seed.Host))
        {
            SeoFindingEmitter.Add(
                findings,
                SeoFindingCodes.SitemapOffHost,
                SiteFindingSeverity.Medium,
                offHost.AbsoluteUri,
                $"O sitemap lista URL de outro host: {offHost.Host}.",
                "Remover do sitemap URLs que não pertencem a este host.");
        }

        var errorKeys = CollectErrorUrls(input.Snapshot);
        foreach (var sameHost in SitemapXmlParser.ParseSameHost(
                     input.Snapshot.SitemapXml,
                     seed.Host,
                     SiteIntelligenceLimits.MaxSitemapUrls))
        {
            if (!errorKeys.Contains(SeoFindingEmitter.UrlKey(sameHost.AbsoluteUri)))
            {
                continue;
            }

            SeoFindingEmitter.Add(
                findings,
                SeoFindingCodes.SitemapUrlHttpError,
                SiteFindingSeverity.High,
                sameHost.AbsoluteUri,
                "A URL do sitemap devolveu 4xx ou 5xx na amostra.",
                "Corrigir o status da URL ou removê-la do sitemap.");
        }

        return findings;
    }

    private static HashSet<string> CollectErrorUrls(SiteCrawlSnapshot snapshot)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var page in snapshot.Pages.Where(page => page.StatusCode is >= 400 and <= 599))
        {
            keys.Add(SeoFindingEmitter.UrlKey(page.Url));
        }

        foreach (var finding in snapshot.Findings.Where(finding =>
                     finding.Code == SiteIntelligenceErrors.HttpError.Code
                     && !string.IsNullOrWhiteSpace(finding.Url)))
        {
            keys.Add(SeoFindingEmitter.UrlKey(finding.Url!));
        }

        return keys;
    }
}
