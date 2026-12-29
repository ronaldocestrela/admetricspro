using FluentAssertions;
using SiteIntelligence.Application.Geo.Rules;
using SiteIntelligence.Domain.Reports;

namespace UnitTests.Backend.SiteIntelligence.Application.Geo;

/// <summary>
/// Testes da regra pura de entidades e NAP (subfase 4.1.4).
/// </summary>
public sealed class EntityGeoRuleTests
{
    private readonly EntityGeoRule _rule = new();

    /// <summary>
    /// Grafias distintas entre title, h1 e JSON-LD viram Geo.BrandSpellingDivergent.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoGrafiaDiverge_DeveEmitirBrandSpellingDivergent()
    {
        var findings = _rule.Evaluate(GeoRuleFixtures.Input(
        [
            GeoRuleFixtures.Page(
                "https://cliente.example/",
                title: "Clinica Aurora",
                h1: ["Clinica Aura"],
                jsonLd: ["{\"@type\":\"Organization\",\"name\":\"Clinica Aurora\"}"]),
        ]));

        findings.Should().Contain(finding =>
            finding.Code == GeoFindingCodes.BrandSpellingDivergent
            && finding.Severity == SiteFindingSeverity.Medium);
    }

    /// <summary>
    /// Title, h1 e JSON-LD alinhados não disparam.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoGrafiaAlinhada_NaoDeveEmitirBrandSpellingDivergent()
    {
        var findings = _rule.Evaluate(GeoRuleFixtures.Input(
            [GeoRuleFixtures.Page("https://cliente.example/")]));

        findings.Should().NotContain(finding => finding.Code == GeoFindingCodes.BrandSpellingDivergent);
    }

    /// <summary>
    /// NAP divergente entre home e contato vira Geo.NapInconsistent.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoNapDiverge_DeveEmitirNapInconsistent()
    {
        var findings = _rule.Evaluate(GeoRuleFixtures.Input(
        [
            GeoRuleFixtures.Page(
                "https://cliente.example/",
                phones: ["11999990000"],
                addresses: ["Rua das Flores, 100"]),
            GeoRuleFixtures.Page(
                "https://cliente.example/contato",
                phones: ["21988887777"],
                addresses: ["Av. Atlantica, 50"]),
        ]));

        findings.Should().Contain(finding =>
            finding.Code == GeoFindingCodes.NapInconsistent
            && finding.Severity == SiteFindingSeverity.Medium);
    }

    /// <summary>
    /// Sem página de contato na amostra a regra de NAP não dispara.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoContatoForaDaAmostra_NaoDeveEmitirNapInconsistent()
    {
        var findings = _rule.Evaluate(GeoRuleFixtures.Input(
        [
            GeoRuleFixtures.Page(
                "https://cliente.example/",
                phones: ["11999990000"],
                addresses: ["Rua das Flores, 100"]),
        ]));

        findings.Should().NotContain(finding => finding.Code == GeoFindingCodes.NapInconsistent);
    }
}
