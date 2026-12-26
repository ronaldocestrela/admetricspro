using FluentAssertions;
using NSubstitute;
using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Application.Seo;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;
using SiteIntelligence.Infrastructure.Seo;

namespace UnitTests.Backend.SiteIntelligence.Application.Seo;

/// <summary>
/// Testes do avaliador SEO: regras, PageSpeed opcional e preservação dos achados de coleta.
/// </summary>
public sealed class SeoFindingEvaluatorTests
{
    /// <summary>
    /// Sem chave a seção de velocidade fica NotMeasured e as regras seguem.
    /// </summary>
    [Fact]
    public async Task EvaluateAsync_QuandoSemChave_DeveMarcarNotMeasured()
    {
        var pageSpeed = Substitute.For<IPageSpeedClient>();
        pageSpeed.IsConfigured.Returns(false);
        var evaluator = CreateEvaluator(pageSpeed);

        var result = await evaluator.EvaluateAsync(
            CleanSnapshot(),
            SeoRuleContext.FromSeed("https://cliente.example/"),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Speed.Status.Should().Be(SeoSpeedStatus.NotMeasured);
        result.Value.Speed.Reason.Should().Be(SeoSpeedNotMeasuredReason.MissingApiKey);
        await pageSpeed.DidNotReceive().MeasureAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>());
        result.Value.Findings.Should().NotContain(finding =>
            finding.Code == SeoFindingCodes.LcpPoor
            || finding.Code == SeoFindingCodes.InpPoor
            || finding.Code == SeoFindingCodes.ClsPoor);
    }

    /// <summary>
    /// Métricas pobres viram achados High.
    /// </summary>
    [Fact]
    public async Task EvaluateAsync_QuandoMetricasPobres_DeveEmitirAchadosHigh()
    {
        var pageSpeed = Substitute.For<IPageSpeedClient>();
        pageSpeed.IsConfigured.Returns(true);
        pageSpeed.MeasureAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>())
            .Returns(BuildingBlocks.Domain.Primitives.Result<PageSpeedMetrics>.Success(
                new PageSpeedMetrics(4200, 610, 0.30)));
        var evaluator = CreateEvaluator(pageSpeed);

        var result = await evaluator.EvaluateAsync(
            CleanSnapshot(),
            SeoRuleContext.FromSeed("https://cliente.example/"),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Speed.Status.Should().Be(SeoSpeedStatus.Measured);
        result.Value.Findings.Should().Contain(finding =>
            finding.Code == SeoFindingCodes.LcpPoor && finding.Severity == SiteFindingSeverity.High);
        result.Value.Findings.Should().Contain(finding => finding.Code == SeoFindingCodes.InpPoor);
        result.Value.Findings.Should().Contain(finding => finding.Code == SeoFindingCodes.ClsPoor);
    }

    /// <summary>
    /// Falha do provedor vira NotMeasured e não derruba a avaliação.
    /// </summary>
    [Fact]
    public async Task EvaluateAsync_QuandoProvedorFalha_DeveSeguirComNotMeasured()
    {
        var pageSpeed = Substitute.For<IPageSpeedClient>();
        pageSpeed.IsConfigured.Returns(true);
        pageSpeed.MeasureAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>())
            .Returns(BuildingBlocks.Domain.Primitives.Result<PageSpeedMetrics>.Failure(
                SiteIntelligenceErrors.UrlUnreachable));
        var evaluator = CreateEvaluator(pageSpeed);

        var result = await evaluator.EvaluateAsync(
            CleanSnapshot(),
            SeoRuleContext.FromSeed("https://cliente.example/"),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Speed.Status.Should().Be(SeoSpeedStatus.NotMeasured);
        result.Value.Speed.Reason.Should().Be(SeoSpeedNotMeasuredReason.ProviderFailed);
    }

    /// <summary>
    /// HTML limpo não emite achado Seo.*.
    /// </summary>
    [Fact]
    public async Task EvaluateAsync_QuandoHtmlLimpo_NaoDeveEmitirSeo()
    {
        var evaluator = CreateEvaluator(UnconfiguredPageSpeed());

        var result = await evaluator.EvaluateAsync(
            CleanSnapshot(),
            SeoRuleContext.FromSeed("https://cliente.example/"),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Findings.Should().NotContain(finding => finding.Code.StartsWith("Seo.", StringComparison.Ordinal));
    }

    /// <summary>
    /// HTML com vários defeitos emite o conjunto esperado e preserva Site.HttpError.
    /// </summary>
    [Fact]
    public async Task EvaluateAsync_QuandoHtmlComDefeitos_DeveEmitirConjuntoEsperado()
    {
        var crawlFinding = SiteFinding.Create(
            SiteIntelligenceErrors.HttpError.Code,
            SiteFindingSeverity.Medium,
            "https://cliente.example/quebrado",
            "A URL devolveu HTTP 404.",
            "Corrigir o status HTTP desta URL ou removê-la do sitemap.").Value;

        var snapshot = new SiteCrawlSnapshot(
            "https://cliente.example/",
            [
                new SiteCrawledPage(
                    "https://cliente.example/",
                    200,
                    "text/html",
                    """
                    <html>
                      <head><meta name="robots" content="noindex" /></head>
                      <body>
                        <img src="/a.png" />
                        <a href="/quebrado">x</a>
                        <p>curto</p>
                      </body>
                    </html>
                    """,
                    true),
                new SiteCrawledPage(
                    "https://cliente.example/quebrado",
                    404,
                    "text/html",
                    "<html><body>missing</body></html>",
                    true),
            ],
            "User-agent: *\nDisallow: /",
            null,
            [crawlFinding],
            2,
            false);

        var evaluator = CreateEvaluator(UnconfiguredPageSpeed());
        var result = await evaluator.EvaluateAsync(
            snapshot,
            SeoRuleContext.FromSeed("https://cliente.example/"),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var codes = result.Value.Findings.Select(finding => finding.Code).ToList();
        codes.Should().Contain(SiteIntelligenceErrors.HttpError.Code);
        codes.Should().Contain(SeoFindingCodes.OfferNoIndex);
        codes.Should().Contain(SeoFindingCodes.CanonicalMissing);
        codes.Should().Contain(SeoFindingCodes.RobotsBlocksRoot);
        codes.Should().Contain(SeoFindingCodes.TitleMissing);
        codes.Should().Contain(SeoFindingCodes.H1Missing);
        codes.Should().Contain(SeoFindingCodes.ImageAltMissing);
        codes.Should().Contain(SeoFindingCodes.InternalLinkBroken);
        codes.Should().Contain(SeoFindingCodes.OfferTextTooShort);
        codes.Should().Contain(SeoFindingCodes.JsonLdMissingOnHome);
        codes.Should().Contain(SeoFindingCodes.SitemapMissing);

        foreach (var finding in result.Value.Findings)
        {
            finding.Evidence.Should().NotContain("<html");
            finding.Evidence.Should().NotContain("<body");
        }
    }

    private static SeoFindingEvaluator CreateEvaluator(IPageSpeedClient pageSpeed) =>
        new(new AngleSharpHtmlPageExtractor(), pageSpeed);

    private static IPageSpeedClient UnconfiguredPageSpeed()
    {
        var pageSpeed = Substitute.For<IPageSpeedClient>();
        pageSpeed.IsConfigured.Returns(false);
        return pageSpeed;
    }

    private static SiteCrawlSnapshot CleanSnapshot()
    {
        const string html = """
            <html>
              <head>
                <title>Oferta principal da clinica</title>
                <meta name="description" content="Descricao unica da pagina de oferta com tamanho adequado." />
                <link rel="canonical" href="https://cliente.example/" />
                <script type="application/ld+json">{"@type":"Organization","name":"Clinica"}</script>
              </head>
              <body>
                <h1>Oferta principal</h1>
                <p>Texto visivel da pagina de oferta com mais de trezentos caracteres para cumprir o minimo configurado da regra de conteudo. O paragrafo segue com detalhes da oferta, publico e chamada para contato da clinica, sem repetir o title e sem deixar a pagina rasa demais para a auditoria deterministica de SEO.</p>
              </body>
            </html>
            """;

        return new SiteCrawlSnapshot(
            "https://cliente.example/",
            [new SiteCrawledPage("https://cliente.example/", 200, "text/html", html, true)],
            "User-agent: *\nDisallow:",
            "<urlset><url><loc>https://cliente.example/</loc></url></urlset>",
            [],
            1,
            false);
    }
}
