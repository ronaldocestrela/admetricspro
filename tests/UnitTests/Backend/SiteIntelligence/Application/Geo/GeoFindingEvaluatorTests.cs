using FluentAssertions;
using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Application.Geo;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;
using SiteIntelligence.Infrastructure.Seo;

namespace UnitTests.Backend.SiteIntelligence.Application.Geo;

/// <summary>
/// Testes do avaliador GEO: regras, preservação dos achados de coleta e snapshot inválido.
/// </summary>
public sealed class GeoFindingEvaluatorTests
{
    /// <summary>
    /// Snapshot nulo devolve Site.ReportInvalid.
    /// </summary>
    [Fact]
    public async Task EvaluateAsync_QuandoSnapshotNulo_DeveRetornarReportInvalid()
    {
        var evaluator = new GeoFindingEvaluator(new AngleSharpHtmlPageExtractor());

        var result = await evaluator.EvaluateAsync(
            null!,
            GeoRuleContext.FromSeed("https://cliente.example/"),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.ReportInvalid.Code);
    }

    /// <summary>
    /// Achados de coleta permanecem e llms.txt ausente vira Geo.LlmsTxtMissing.
    /// </summary>
    [Fact]
    public async Task EvaluateAsync_QuandoLlmsTxtAusente_DevePreservarColetaEEmitirGeo()
    {
        var crawlFinding = SiteFinding.Create(
            SiteIntelligenceErrors.HttpError.Code,
            SiteFindingSeverity.Medium,
            "https://cliente.example/quebrado",
            "A URL devolveu HTTP 404.",
            "Corrigir o status HTTP desta URL ou removê-la do sitemap.").Value;

        var html = """
            <html>
              <head>
                <title>Clinica Aurora</title>
                <script type="application/ld+json">{"@type":"Organization","name":"Clinica Aurora"}</script>
              </head>
              <body>
                <h1>Clinica Aurora</h1>
                <p>Consultoria de marketing digital para clinicas com captacao de leads.</p>
                <h2>Perguntas frequentes</h2>
                <p>Como contrato?</p>
              </body>
            </html>
            """;

        var snapshot = new SiteCrawlSnapshot(
            "https://cliente.example/",
            [new SiteCrawledPage("https://cliente.example/", 200, "text/html", html, true)],
            "User-agent: GPTBot\nDisallow: /",
            "<urlset></urlset>",
            [crawlFinding],
            1,
            false,
            null);

        var evaluator = new GeoFindingEvaluator(new AngleSharpHtmlPageExtractor());
        var result = await evaluator.EvaluateAsync(
            snapshot,
            GeoRuleContext.FromSeed("https://cliente.example/", "Clinica Aurora", GeoRuleFixtures.DefaultOffer),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var codes = result.Value.Findings.Select(finding => finding.Code).ToList();
        codes.Should().Contain(SiteIntelligenceErrors.HttpError.Code);
        codes.Should().Contain(GeoFindingCodes.LlmsTxtMissing);
        codes.Should().Contain(GeoFindingCodes.AiCrawlerBlocked);
        codes.Should().Contain(SeoFindingCodes.FaqWithoutSchema);

        foreach (var finding in result.Value.Findings)
        {
            finding.Evidence.Should().NotContain("<html");
        }
    }
}
