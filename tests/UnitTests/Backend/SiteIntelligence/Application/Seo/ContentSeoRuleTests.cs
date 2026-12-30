using FluentAssertions;
using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Application.Seo.Rules;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;

namespace UnitTests.Backend.SiteIntelligence.Application.Seo;

/// <summary>
/// Testes da regra pura de conteúdo e mídia (subfase 2.2.3).
/// </summary>
public sealed class ContentSeoRuleTests
{
    private readonly ContentSeoRule _rule = new();

    /// <summary>
    /// Imagem sem alt vira Seo.ImageAltMissing.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoImagemSemAlt_DeveEmitirImageAltMissing()
    {
        var findings = _rule.Evaluate(SeoRuleFixtures.Input(
        [
            SeoRuleFixtures.Page(
                "https://cliente.example/",
                images: [new ExtractedHtmlImage("/a.png", HasAlt: false, Alt: null)]),
        ]));

        findings.Should().Contain(finding =>
            finding.Code == SeoFindingCodes.ImageAltMissing
            && finding.Severity == SiteFindingSeverity.Medium);
    }

    /// <summary>
    /// alt vazio não dispara a regra.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoAltVazio_NaoDeveEmitirImageAltMissing()
    {
        var findings = _rule.Evaluate(SeoRuleFixtures.Input(
        [
            SeoRuleFixtures.Page(
                "https://cliente.example/",
                images: [new ExtractedHtmlImage("/a.png", HasAlt: true, Alt: string.Empty)]),
        ]));

        findings.Should().NotContain(finding => finding.Code == SeoFindingCodes.ImageAltMissing);
    }

    /// <summary>
    /// Link interno cujo status coletado é 404 vira Seo.InternalLinkBroken.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoLinkInterno404Coletado_DeveEmitirInternalLinkBroken()
    {
        var home = SeoRuleFixtures.Page(
            "https://cliente.example/",
            hrefs: ["https://cliente.example/quebrado"]);
        var broken = SeoRuleFixtures.Page("https://cliente.example/quebrado", status: 404);
        var crawled = new[]
        {
            new SiteCrawledPage("https://cliente.example/", 200, "text/html", "<html></html>", true),
            new SiteCrawledPage("https://cliente.example/quebrado", 404, "text/html", "<html></html>", true),
        };

        var findings = _rule.Evaluate(SeoRuleFixtures.Input([home, broken], crawledPages: crawled));

        findings.Should().Contain(finding =>
            finding.Code == SeoFindingCodes.InternalLinkBroken
            && finding.Severity == SiteFindingSeverity.High);
    }

    /// <summary>
    /// Href interno que não entrou na amostra não vira achado.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoLinkNaoAmostrado_NaoDeveEmitirInternalLinkBroken()
    {
        var findings = _rule.Evaluate(SeoRuleFixtures.Input(
        [
            SeoRuleFixtures.Page(
                "https://cliente.example/",
                hrefs: ["https://cliente.example/ainda-nao-coletado"]),
        ]));

        findings.Should().NotContain(finding => finding.Code == SeoFindingCodes.InternalLinkBroken);
    }

    /// <summary>
    /// Achado de coleta Site.HttpError também conta como status coletado.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoHttpErrorDaColeta_DeveEmitirInternalLinkBroken()
    {
        var created = SiteFinding.Create(
            SiteIntelligenceErrors.HttpError.Code,
            SiteFindingSeverity.Medium,
            "https://cliente.example/quebrado",
            "A URL devolveu HTTP 404.",
            "Corrigir o status HTTP desta URL ou removê-la do sitemap.");
        created.IsSuccess.Should().BeTrue();

        var home = SeoRuleFixtures.Page(
            "https://cliente.example/",
            hrefs: ["https://cliente.example/quebrado"]);

        var findings = _rule.Evaluate(SeoRuleFixtures.Input(
            [home],
            crawlFindings: [created.Value]));

        findings.Should().Contain(finding => finding.Code == SeoFindingCodes.InternalLinkBroken);
    }

    /// <summary>
    /// Página de oferta com texto visível abaixo do mínimo vira Seo.OfferTextTooShort.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoOfertaComPoucoTexto_DeveEmitirOfferTextTooShort()
    {
        var findings = _rule.Evaluate(SeoRuleFixtures.Input(
        [
            SeoRuleFixtures.Page("https://cliente.example/", visibleText: "curto"),
        ]));

        findings.Should().Contain(finding =>
            finding.Code == SeoFindingCodes.OfferTextTooShort
            && finding.Severity == SiteFindingSeverity.High);
    }

    /// <summary>
    /// Página interna curta não dispara a regra da oferta.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoPaginaInternaCurta_NaoDeveEmitirOfferTextTooShort()
    {
        var findings = _rule.Evaluate(SeoRuleFixtures.Input(
        [
            SeoRuleFixtures.Page("https://cliente.example/"),
            SeoRuleFixtures.Page("https://cliente.example/sobre", visibleText: "curto"),
        ]));

        findings.Should().NotContain(finding => finding.Code == SeoFindingCodes.OfferTextTooShort);
    }
}
