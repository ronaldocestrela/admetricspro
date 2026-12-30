using FluentAssertions;
using SiteIntelligence.Application.Geo;
using SiteIntelligence.Application.Geo.Rules;
using SiteIntelligence.Domain.Reports;

namespace UnitTests.Backend.SiteIntelligence.Application.Geo;

/// <summary>
/// Testes da regra pura de perguntas frequentes (subfase 4.1.5).
/// </summary>
public sealed class FaqGeoRuleTests
{
    private readonly FaqGeoRule _rule = new();

    /// <summary>
    /// Oferta sem FAQ e com Offer no contexto vira Geo.FaqMissing.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoOfertaSemFaq_DeveEmitirFaqMissing()
    {
        var findings = _rule.Evaluate(GeoRuleFixtures.Input(
        [
            GeoRuleFixtures.Page("https://cliente.example/", hasVisibleFaq: false),
        ]));

        findings.Should().ContainSingle(finding =>
            finding.Code == GeoFindingCodes.FaqMissing
            && finding.Severity == SiteFindingSeverity.Medium);
    }

    /// <summary>
    /// Sem Offer no contexto a regra de FAQ ausente não dispara.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoOfferAusente_NaoDeveEmitirFaqMissing()
    {
        var findings = _rule.Evaluate(GeoRuleFixtures.Input(
            [GeoRuleFixtures.Page("https://cliente.example/", hasVisibleFaq: false)],
            context: GeoRuleContext.FromSeed("https://cliente.example/", GeoRuleFixtures.DefaultBrand, offer: null)));

        findings.Should().NotContain(finding => finding.Code == GeoFindingCodes.FaqMissing);
    }

    /// <summary>
    /// FAQ visível sem schema reutiliza Seo.FaqWithoutSchema.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoFaqSemSchema_DeveReusarCodigoSeo()
    {
        var findings = _rule.Evaluate(GeoRuleFixtures.Input(
        [
            GeoRuleFixtures.Page(
                "https://cliente.example/",
                hasVisibleFaq: true,
                jsonLd: ["{\"@type\":\"Organization\",\"name\":\"Clinica Aurora\"}"]),
        ]));

        findings.Should().Contain(finding => finding.Code == SeoFindingCodes.FaqWithoutSchema);
        findings.Should().NotContain(finding => finding.Code == GeoFindingCodes.FaqMissing);
        findings.Should().NotContain(finding => finding.Code.StartsWith("Geo.FaqWithout", StringComparison.Ordinal));
    }

    /// <summary>
    /// FAQ visível com FAQPage não gera achado.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoFaqComSchema_NaoDeveEmitirAchado()
    {
        var findings = _rule.Evaluate(GeoRuleFixtures.Input(
        [
            GeoRuleFixtures.Page(
                "https://cliente.example/",
                hasVisibleFaq: true,
                jsonLd:
                [
                    "{\"@type\":\"Organization\",\"name\":\"Clinica Aurora\"}",
                    "{\"@type\":\"FAQPage\"}",
                ]),
        ]));

        findings.Should().BeEmpty();
    }
}
