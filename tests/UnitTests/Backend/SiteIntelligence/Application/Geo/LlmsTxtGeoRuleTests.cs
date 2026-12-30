using FluentAssertions;
using SiteIntelligence.Application.Geo;
using SiteIntelligence.Application.Geo.Rules;
using SiteIntelligence.Domain.Reports;

namespace UnitTests.Backend.SiteIntelligence.Application.Geo;

/// <summary>
/// Testes da regra pura de llms.txt (subfase 4.1.1).
/// </summary>
public sealed class LlmsTxtGeoRuleTests
{
    private readonly LlmsTxtGeoRule _rule = new();

    /// <summary>
    /// llms.txt ausente vira Geo.LlmsTxtMissing.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoLlmsTxtAusente_DeveEmitirLlmsTxtMissing()
    {
        var findings = _rule.Evaluate(GeoRuleFixtures.Input(
            [GeoRuleFixtures.Page("https://cliente.example/")],
            llmsTxt: null));

        findings.Should().ContainSingle(finding =>
            finding.Code == GeoFindingCodes.LlmsTxtMissing
            && finding.Severity == SiteFindingSeverity.Medium);
    }

    /// <summary>
    /// Corpo vazio também conta como ausente.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoLlmsTxtVazio_DeveEmitirLlmsTxtMissing()
    {
        var findings = _rule.Evaluate(GeoRuleFixtures.Input(
            [GeoRuleFixtures.Page("https://cliente.example/")],
            llmsTxt: "   "));

        findings.Should().Contain(finding => finding.Code == GeoFindingCodes.LlmsTxtMissing);
    }

    /// <summary>
    /// Marca divergente no llms.txt vira Geo.BrandInconsistent.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoMarcaDiverge_DeveEmitirBrandInconsistent()
    {
        var findings = _rule.Evaluate(GeoRuleFixtures.Input(
            [GeoRuleFixtures.Page("https://cliente.example/")],
            llmsTxt: "# Outra Marca\n> Texto."));

        findings.Should().ContainSingle(finding =>
            finding.Code == GeoFindingCodes.BrandInconsistent
            && finding.Severity == SiteFindingSeverity.Medium);
        findings.Should().NotContain(finding => finding.Code == GeoFindingCodes.LlmsTxtMissing);
    }

    /// <summary>
    /// Sem nome de workspace a regra de marca não dispara.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoWorkspaceSemNome_NaoDeveEmitirBrandInconsistent()
    {
        var findings = _rule.Evaluate(GeoRuleFixtures.Input(
            [GeoRuleFixtures.Page("https://cliente.example/")],
            llmsTxt: "# Outra Marca",
            context: GeoRuleContext.FromSeed("https://cliente.example/", workspaceName: null, offer: GeoRuleFixtures.DefaultOffer)));

        findings.Should().NotContain(finding => finding.Code == GeoFindingCodes.BrandInconsistent);
    }

    /// <summary>
    /// llms.txt alinhado à marca não gera achado.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoLlmsTxtAlinhado_NaoDeveEmitirAchado()
    {
        var findings = _rule.Evaluate(GeoRuleFixtures.Input(
            [GeoRuleFixtures.Page("https://cliente.example/")]));

        findings.Should().BeEmpty();
    }
}
