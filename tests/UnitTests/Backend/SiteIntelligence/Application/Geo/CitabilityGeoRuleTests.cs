using FluentAssertions;
using SiteIntelligence.Application.Geo.Rules;
using SiteIntelligence.Domain.Reports;

namespace UnitTests.Backend.SiteIntelligence.Application.Geo;

/// <summary>
/// Testes da regra pura de citabilidade da oferta (subfase 4.1.3).
/// </summary>
public sealed class CitabilityGeoRuleTests
{
    private readonly CitabilityGeoRule _rule = new();

    /// <summary>
    /// Oferta ausente nos primeiros 500 caracteres vira Geo.OfferDefinitionMissing.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoOfertaNaoApareceNoInicio_DeveEmitirOfferDefinitionMissing()
    {
        var findings = _rule.Evaluate(GeoRuleFixtures.Input(
        [
            GeoRuleFixtures.Page(
                "https://cliente.example/",
                visibleText: new string('x', 520) + " " + GeoRuleFixtures.DefaultOffer),
        ]));

        findings.Should().Contain(finding =>
            finding.Code == GeoFindingCodes.OfferDefinitionMissing
            && finding.Severity == SiteFindingSeverity.High);
    }

    /// <summary>
    /// Sem autor nem organização vira Geo.AuthorMissing.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoSemAutor_DeveEmitirAuthorMissing()
    {
        var findings = _rule.Evaluate(GeoRuleFixtures.Input(
        [
            GeoRuleFixtures.Page(
                "https://cliente.example/",
                jsonLd: [],
                authorName: null,
                hasIdentifiableAuthor: false),
        ]));

        findings.Should().Contain(finding =>
            finding.Code == GeoFindingCodes.AuthorMissing
            && finding.Severity == SiteFindingSeverity.Medium);
    }

    /// <summary>
    /// Artigo sem data vira Geo.ArticleDateMissing.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoArtigoSemData_DeveEmitirArticleDateMissing()
    {
        var findings = _rule.Evaluate(GeoRuleFixtures.Input(
        [
            GeoRuleFixtures.Page(
                "https://cliente.example/",
                looksLikeArticle: true,
                hasVisibleDate: false),
        ]));

        findings.Should().Contain(finding =>
            finding.Code == GeoFindingCodes.ArticleDateMissing
            && finding.Severity == SiteFindingSeverity.Medium);
    }

    /// <summary>
    /// Página comercial sem cara de artigo não exige data.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoNaoEArtigo_NaoDeveEmitirArticleDateMissing()
    {
        var findings = _rule.Evaluate(GeoRuleFixtures.Input(
            [GeoRuleFixtures.Page("https://cliente.example/")]));

        findings.Should().NotContain(finding => finding.Code == GeoFindingCodes.ArticleDateMissing);
    }

    /// <summary>
    /// Percentual sem fonte no mesmo bloco vira Geo.UnsourcedStatistic.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoPercentualSemFonte_DeveEmitirUnsourcedStatistic()
    {
        var findings = _rule.Evaluate(GeoRuleFixtures.Input(
        [
            GeoRuleFixtures.Page(
                "https://cliente.example/",
                visibleBlocks: ["Crescemos 40% no ultimo ano.", GeoRuleFixtures.DefaultOffer]),
        ]));

        findings.Should().Contain(finding =>
            finding.Code == GeoFindingCodes.UnsourcedStatistic
            && finding.Severity == SiteFindingSeverity.Low);
    }

    /// <summary>
    /// Percentual com fonte no mesmo bloco não dispara.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoPercentualComFonte_NaoDeveEmitirUnsourcedStatistic()
    {
        var findings = _rule.Evaluate(GeoRuleFixtures.Input(
        [
            GeoRuleFixtures.Page(
                "https://cliente.example/",
                visibleBlocks: ["Crescemos 40% segundo pesquisa interna.", GeoRuleFixtures.DefaultOffer]),
        ]));

        findings.Should().NotContain(finding => finding.Code == GeoFindingCodes.UnsourcedStatistic);
    }
}
