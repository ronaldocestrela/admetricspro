using SiteIntelligence.Application.Crawl;

namespace SiteIntelligence.Application.Seo;

/// <summary>
/// Entrada das regras SEO puras: snapshot, páginas extraídas e contexto.
/// </summary>
/// <param name="Snapshot">Snapshot do crawl limitado.</param>
/// <param name="Pages">Páginas HTML já extraídas.</param>
/// <param name="Context">Contexto da oferta, workspace e teto de texto.</param>
public sealed record SeoRuleInput(
    SiteCrawlSnapshot Snapshot,
    IReadOnlyList<ExtractedHtmlPage> Pages,
    SeoRuleContext Context);
