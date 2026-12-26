using FluentAssertions;
using SiteIntelligence.Application.Seo;
using SiteIntelligence.Application.Seo.Rules;
using SiteIntelligence.Domain.Reports;

namespace UnitTests.Backend.SiteIntelligence.Application.Seo;

/// <summary>
/// Testes da regra pura de dados estruturados (subfase 2.2.4).
/// </summary>
public sealed class StructuredDataSeoRuleTests
{
    private readonly StructuredDataSeoRule _rule = new();

    /// <summary>
    /// Home sem JSON-LD vira Seo.JsonLdMissingOnHome.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoHomeSemJsonLd_DeveEmitirJsonLdMissingOnHome()
    {
        var findings = _rule.Evaluate(SeoRuleFixtures.Input(
        [
            SeoRuleFixtures.Page("https://cliente.example/", jsonLd: []),
        ]));

        findings.Should().Contain(finding =>
            finding.Code == SeoFindingCodes.JsonLdMissingOnHome
            && finding.Severity == SiteFindingSeverity.Medium);
    }

    /// <summary>
    /// Sem nome de workspace a regra de Organization não dispara.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoWorkspaceSemNome_NaoDeveEmitirOrganizationNameMismatch()
    {
        var findings = _rule.Evaluate(SeoRuleFixtures.Input(
        [
            SeoRuleFixtures.Page(
                "https://cliente.example/",
                jsonLd: ["{\"@type\":\"Organization\",\"name\":\"Outro Nome\"}"]),
        ]));

        findings.Should().NotContain(finding => finding.Code == SeoFindingCodes.OrganizationNameMismatch);
    }

    /// <summary>
    /// Nome divergente no JSON-LD vira Seo.OrganizationNameMismatch.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoNomeDiverge_DeveEmitirOrganizationNameMismatch()
    {
        var findings = _rule.Evaluate(SeoRuleFixtures.Input(
            [
                SeoRuleFixtures.Page(
                    "https://cliente.example/",
                    jsonLd: ["{\"@type\":\"LocalBusiness\",\"name\":\"Outro Nome\"}"]),
            ],
            context: SeoRuleContext.FromSeed("https://cliente.example/", "Clinica Aurora")));

        findings.Should().Contain(finding => finding.Code == SeoFindingCodes.OrganizationNameMismatch);
    }

    /// <summary>
    /// Nome alinhado não dispara o achado.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoNomeAlinhado_NaoDeveEmitirOrganizationNameMismatch()
    {
        var findings = _rule.Evaluate(SeoRuleFixtures.Input(
            [
                SeoRuleFixtures.Page(
                    "https://cliente.example/",
                    jsonLd: ["{\"@type\":\"Organization\",\"name\":\"Clinica Aurora\"}"]),
            ],
            context: SeoRuleContext.FromSeed("https://cliente.example/", "Clinica Aurora")));

        findings.Should().NotContain(finding => finding.Code == SeoFindingCodes.OrganizationNameMismatch);
    }

    /// <summary>
    /// FAQ visível sem FAQPage vira Seo.FaqWithoutSchema.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoFaqSemSchema_DeveEmitirFaqWithoutSchema()
    {
        var findings = _rule.Evaluate(SeoRuleFixtures.Input(
        [
            SeoRuleFixtures.Page(
                "https://cliente.example/",
                jsonLd: ["{\"@type\":\"Organization\",\"name\":\"Clinica\"}"],
                hasVisibleFaq: true),
        ]));

        findings.Should().Contain(finding => finding.Code == SeoFindingCodes.FaqWithoutSchema);
    }

    /// <summary>
    /// FAQ visível com FAQPage não dispara o achado.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoFaqComSchema_NaoDeveEmitirFaqWithoutSchema()
    {
        var findings = _rule.Evaluate(SeoRuleFixtures.Input(
        [
            SeoRuleFixtures.Page(
                "https://cliente.example/",
                jsonLd: ["{\"@type\":\"FAQPage\",\"mainEntity\":[]}"],
                hasVisibleFaq: true),
        ]));

        findings.Should().NotContain(finding => finding.Code == SeoFindingCodes.FaqWithoutSchema);
    }
}
