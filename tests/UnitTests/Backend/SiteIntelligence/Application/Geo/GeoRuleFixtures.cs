using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Application.Geo;
using SiteIntelligence.Domain.Reports;

namespace UnitTests.Backend.SiteIntelligence.Application.Geo;

/// <summary>
/// Fixtures de páginas extraídas e contexto para as regras GEO puras.
/// </summary>
internal static class GeoRuleFixtures
{
    /// <summary>Oferta padrão dos testes, com tokens significativos.</summary>
    public const string DefaultOffer = "Consultoria de marketing digital para clinicas";

    /// <summary>Marca padrão alinhada ao llms.txt e ao JSON-LD.</summary>
    public const string DefaultBrand = "Clinica Aurora";

    /// <summary>
    /// Monta o input das regras com snapshot mínimo.
    /// </summary>
    public static GeoRuleInput Input(
        IReadOnlyList<ExtractedHtmlPage> pages,
        string seedUrl = "https://cliente.example/",
        string? robotsTxt = "User-agent: *\nDisallow:",
        string? llmsTxt = "# Clinica Aurora\n> Consultoria.",
        IReadOnlyList<SiteFinding>? crawlFindings = null,
        GeoRuleContext? context = null)
    {
        var snapshotPages = pages.Select(page => new SiteCrawledPage(
            page.Url,
            page.StatusCode,
            "text/html",
            "<html></html>",
            page.IsHtml)).ToList();

        var snapshot = new SiteCrawlSnapshot(
            seedUrl,
            snapshotPages,
            robotsTxt,
            "<urlset></urlset>",
            crawlFindings ?? [],
            snapshotPages.Count,
            false,
            llmsTxt);

        return new GeoRuleInput(
            snapshot,
            pages,
            context ?? GeoRuleContext.FromSeed(seedUrl, DefaultBrand, DefaultOffer));
    }

    /// <summary>
    /// Página extraída com defaults de um HTML citável.
    /// </summary>
    public static ExtractedHtmlPage Page(
        string url,
        int status = 200,
        bool isHtml = true,
        string? title = DefaultBrand,
        IReadOnlyList<string>? h1 = null,
        IReadOnlyList<string>? jsonLd = null,
        string? visibleText = null,
        bool hasVisibleFaq = true,
        string? authorName = "Ana Silva",
        bool hasIdentifiableAuthor = true,
        string? publishedDate = null,
        bool hasVisibleDate = false,
        bool looksLikeArticle = false,
        IReadOnlyList<string>? phones = null,
        IReadOnlyList<string>? addresses = null,
        IReadOnlyList<string>? visibleBlocks = null)
    {
        h1 ??= [DefaultBrand];
        jsonLd ??= ["{\"@type\":\"Organization\",\"name\":\"Clinica Aurora\"}"];
        visibleText ??= DefaultOffer + " com captacao de leads e atendimento consultivo para a praca local.";
        visibleBlocks ??= [visibleText];

        return new ExtractedHtmlPage(
            url,
            status,
            isHtml,
            title,
            "Descricao da oferta.",
            url,
            [],
            false,
            h1,
            [],
            [],
            jsonLd,
            visibleText,
            hasVisibleFaq,
            authorName,
            hasIdentifiableAuthor,
            publishedDate,
            hasVisibleDate,
            looksLikeArticle,
            phones ?? [],
            addresses ?? [],
            visibleBlocks);
    }
}
