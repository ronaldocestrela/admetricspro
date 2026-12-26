using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Application.Seo;
using SiteIntelligence.Domain.Reports;

namespace UnitTests.Backend.SiteIntelligence.Application.Seo;

/// <summary>
/// Fixtures de páginas extraídas e contexto para as regras SEO puras.
/// </summary>
internal static class SeoRuleFixtures
{
    private const string DefaultCanonical = "\u0001";

    /// <summary>
    /// Monta o input das regras com snapshot mínimo.
    /// </summary>
    public static SeoRuleInput Input(
        IReadOnlyList<ExtractedHtmlPage> pages,
        string seedUrl = "https://cliente.example/",
        string? robotsTxt = "User-agent: *\nDisallow:",
        string? sitemapXml = "<urlset></urlset>",
        IReadOnlyList<SiteFinding>? crawlFindings = null,
        SeoRuleContext? context = null,
        IReadOnlyList<SiteCrawledPage>? crawledPages = null)
    {
        var snapshotPages = crawledPages ?? pages.Select(page => new SiteCrawledPage(
            page.Url,
            page.StatusCode,
            "text/html",
            "<html></html>",
            page.IsHtml)).ToList();

        var snapshot = new SiteCrawlSnapshot(
            seedUrl,
            snapshotPages,
            robotsTxt,
            sitemapXml,
            crawlFindings ?? [],
            snapshotPages.Count,
            false);

        return new SeoRuleInput(snapshot, pages, context ?? SeoRuleContext.FromSeed(seedUrl));
    }

    /// <summary>
    /// Página extraída com defaults de um HTML saudável.
    /// </summary>
    public static ExtractedHtmlPage Page(
        string url,
        int status = 200,
        bool isHtml = true,
        string? title = "Oferta principal da clinica",
        string? description = "Descricao unica da pagina de oferta com tamanho adequado.",
        string? canonical = DefaultCanonical,
        bool hasNoIndex = false,
        IReadOnlyList<string>? h1 = null,
        IReadOnlyList<ExtractedHtmlImage>? images = null,
        IReadOnlyList<string>? hrefs = null,
        IReadOnlyList<string>? jsonLd = null,
        string? visibleText = null,
        bool hasVisibleFaq = false)
    {
        if (canonical == DefaultCanonical)
        {
            canonical = url;
        }
        h1 ??= ["Oferta principal"];
        visibleText ??= new string('x', 320);
        jsonLd ??= ["{\"@type\":\"Organization\",\"name\":\"Clinica\"}"];

        return new ExtractedHtmlPage(
            url,
            status,
            isHtml,
            title,
            description,
            canonical,
            hasNoIndex ? ["noindex"] : [],
            hasNoIndex,
            h1,
            images ?? [],
            hrefs ?? [],
            jsonLd,
            visibleText,
            hasVisibleFaq);
    }
}
