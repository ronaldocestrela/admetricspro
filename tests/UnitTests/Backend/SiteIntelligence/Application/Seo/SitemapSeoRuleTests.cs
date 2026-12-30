using FluentAssertions;
using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Application.Seo.Rules;
using SiteIntelligence.Domain.Reports;

namespace UnitTests.Backend.SiteIntelligence.Application.Seo;

/// <summary>
/// Testes da regra pura de sitemap (subfase 2.2.5).
/// </summary>
public sealed class SitemapSeoRuleTests
{
    private readonly SitemapSeoRule _rule = new();

    /// <summary>
    /// sitemap.xml ausente vira Seo.SitemapMissing.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoSitemapAusente_DeveEmitirSitemapMissing()
    {
        var findings = _rule.Evaluate(SeoRuleFixtures.Input(
            [SeoRuleFixtures.Page("https://cliente.example/")],
            sitemapXml: null));

        findings.Should().Contain(finding =>
            finding.Code == SeoFindingCodes.SitemapMissing
            && finding.Severity == SiteFindingSeverity.Medium);
    }

    /// <summary>
    /// loc de outro host vira Seo.SitemapOffHost.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoSitemapTemOutroHost_DeveEmitirSitemapOffHost()
    {
        const string xml = """
            <urlset>
              <url><loc>https://cliente.example/oferta</loc></url>
              <url><loc>https://outro.example/fora</loc></url>
            </urlset>
            """;

        var findings = _rule.Evaluate(SeoRuleFixtures.Input(
            [SeoRuleFixtures.Page("https://cliente.example/")],
            sitemapXml: xml));

        findings.Should().Contain(finding => finding.Code == SeoFindingCodes.SitemapOffHost);
        findings.Single(finding => finding.Code == SeoFindingCodes.SitemapOffHost)
            .Evidence.Should().Contain("outro.example");
    }

    /// <summary>
    /// URL do sitemap com 404 na amostra vira Seo.SitemapUrlHttpError.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoUrlDoSitemap404_DeveEmitirSitemapUrlHttpError()
    {
        const string xml = """
            <urlset>
              <url><loc>https://cliente.example/sumiu</loc></url>
            </urlset>
            """;
        var crawled = new[]
        {
            new SiteCrawledPage("https://cliente.example/", 200, "text/html", "<html></html>", true),
            new SiteCrawledPage("https://cliente.example/sumiu", 404, "text/html", "<html></html>", true),
        };

        var findings = _rule.Evaluate(SeoRuleFixtures.Input(
            [SeoRuleFixtures.Page("https://cliente.example/")],
            sitemapXml: xml,
            crawledPages: crawled));

        findings.Should().Contain(finding =>
            finding.Code == SeoFindingCodes.SitemapUrlHttpError
            && finding.Severity == SiteFindingSeverity.High);
    }

    /// <summary>
    /// Sitemap só com URLs do mesmo host e status 2xx não emite achado.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoSitemapLimpo_NaoDeveEmitirAchado()
    {
        const string xml = """
            <urlset>
              <url><loc>https://cliente.example/</loc></url>
            </urlset>
            """;

        var findings = _rule.Evaluate(SeoRuleFixtures.Input(
            [SeoRuleFixtures.Page("https://cliente.example/")],
            sitemapXml: xml));

        findings.Should().BeEmpty();
    }
}
