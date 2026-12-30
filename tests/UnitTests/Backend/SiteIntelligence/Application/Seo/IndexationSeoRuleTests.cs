using FluentAssertions;
using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Application.Seo;
using SiteIntelligence.Application.Seo.Rules;
using SiteIntelligence.Domain.Reports;

namespace UnitTests.Backend.SiteIntelligence.Application.Seo;

/// <summary>
/// Testes da regra pura de indexação (subfase 2.2.1).
/// </summary>
public sealed class IndexationSeoRuleTests
{
    private readonly IndexationSeoRule _rule = new();

    /// <summary>
    /// noindex na página de oferta vira Seo.OfferNoIndex.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoOfertaTemNoIndex_DeveEmitirOfferNoIndex()
    {
        var input = Input(
            pages: [Extracted("https://cliente.example/", hasNoIndex: true)],
            robotsTxt: "User-agent: *\nDisallow:");

        var findings = _rule.Evaluate(input);

        findings.Should().ContainSingle(finding => finding.Code == SeoFindingCodes.OfferNoIndex);
        findings.Single(finding => finding.Code == SeoFindingCodes.OfferNoIndex).Severity
            .Should().Be(SiteFindingSeverity.High);
    }

    /// <summary>
    /// Página interna com noindex não dispara a regra da oferta.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoNoIndexNaoEOferta_NaoDeveEmitirOfferNoIndex()
    {
        var input = Input(
            pages:
            [
                Extracted("https://cliente.example/"),
                Extracted("https://cliente.example/rascunho", hasNoIndex: true),
            ]);

        _rule.Evaluate(input).Should().NotContain(finding => finding.Code == SeoFindingCodes.OfferNoIndex);
    }

    /// <summary>
    /// Página HTML 2xx sem canonical vira Seo.CanonicalMissing.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoCanonicalAusente_DeveEmitirCanonicalMissing()
    {
        var input = Input(pages: [Extracted("https://cliente.example/", canonical: null)]);

        var findings = _rule.Evaluate(input);

        findings.Should().Contain(finding =>
            finding.Code == SeoFindingCodes.CanonicalMissing
            && finding.Url == "https://cliente.example/"
            && finding.Severity == SiteFindingSeverity.Medium);
    }

    /// <summary>
    /// Canonical para outro host vira Seo.CanonicalOffHost.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoCanonicalDeOutroHost_DeveEmitirCanonicalOffHost()
    {
        var input = Input(pages:
        [
            Extracted("https://cliente.example/", canonical: "https://outro.example/"),
        ]);

        var findings = _rule.Evaluate(input);

        findings.Should().Contain(finding =>
            finding.Code == SeoFindingCodes.CanonicalOffHost
            && finding.Severity == SiteFindingSeverity.High);
        findings.Should().NotContain(finding => finding.Code == SeoFindingCodes.CanonicalMissing);
    }

    /// <summary>
    /// Canonical no mesmo host não gera achado de canonical.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoCanonicalMesmoHost_NaoDeveEmitirCanonical()
    {
        var input = Input(pages:
        [
            Extracted("https://cliente.example/", canonical: "https://cliente.example/"),
        ]);

        _rule.Evaluate(input).Should().NotContain(finding =>
            finding.Code == SeoFindingCodes.CanonicalMissing
            || finding.Code == SeoFindingCodes.CanonicalOffHost);
    }

    /// <summary>
    /// robots.txt bloqueando / vira Seo.RobotsBlocksRoot.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoRobotsBloqueiaRaiz_DeveEmitirRobotsBlocksRoot()
    {
        var input = Input(
            pages: [Extracted("https://cliente.example/", canonical: "https://cliente.example/")],
            robotsTxt: "User-agent: *\nDisallow: /");

        var findings = _rule.Evaluate(input);

        findings.Should().Contain(finding =>
            finding.Code == SeoFindingCodes.RobotsBlocksRoot
            && finding.Severity == SiteFindingSeverity.Critical);
    }

    /// <summary>
    /// Página 404 não passa pela regra de canonical.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoPagina404_NaoDeveEmitirCanonicalMissing()
    {
        var input = Input(pages:
        [
            Extracted("https://cliente.example/sumiu", status: 404, canonical: null),
        ]);

        _rule.Evaluate(input).Should().NotContain(finding => finding.Code == SeoFindingCodes.CanonicalMissing);
    }

    /// <summary>
    /// Evidência cita o observado e não despeja HTML.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoEmiteAchado_EvidenciaNaoContemHtml()
    {
        var input = Input(pages: [Extracted("https://cliente.example/", hasNoIndex: true, canonical: null)]);

        foreach (var finding in _rule.Evaluate(input))
        {
            finding.Evidence.Should().NotContain("<html");
            finding.Evidence.Length.Should().BeLessThanOrEqualTo(SiteIntelligenceLimits.MaxEvidenceLength);
        }
    }

    private static SeoRuleInput Input(
        IReadOnlyList<ExtractedHtmlPage> pages,
        string? robotsTxt = "User-agent: *\nDisallow:") =>
        SeoRuleFixtures.Input(pages, robotsTxt: robotsTxt);

    private static ExtractedHtmlPage Extracted(
        string url,
        int status = 200,
        bool hasNoIndex = false,
        string? canonical = "https://cliente.example/") =>
        SeoRuleFixtures.Page(url, status, hasNoIndex: hasNoIndex, canonical: canonical);
}
