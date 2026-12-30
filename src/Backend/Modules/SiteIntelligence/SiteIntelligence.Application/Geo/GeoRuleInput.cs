using SiteIntelligence.Application.Crawl;

namespace SiteIntelligence.Application.Geo;

/// <summary>
/// Entrada das regras GEO puras: snapshot, páginas extraídas e contexto.
/// </summary>
/// <param name="Snapshot">Snapshot do crawl limitado.</param>
/// <param name="Pages">Páginas HTML já extraídas.</param>
/// <param name="Context">Contexto da oferta, workspace e marca.</param>
public sealed record GeoRuleInput(
    SiteCrawlSnapshot Snapshot,
    IReadOnlyList<ExtractedHtmlPage> Pages,
    GeoRuleContext Context);
