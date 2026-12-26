using FluentAssertions;
using SiteIntelligence.Application.Seo;
using SiteIntelligence.Application.Seo.Rules;
using SiteIntelligence.Domain.Reports;

namespace UnitTests.Backend.SiteIntelligence.Application.Seo;

/// <summary>
/// Testes da regra pura de metadados (subfase 2.2.2).
/// </summary>
public sealed class MetadataSeoRuleTests
{
    private readonly MetadataSeoRule _rule = new();

    /// <summary>
    /// Title ausente vira Seo.TitleMissing.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoTitleAusente_DeveEmitirTitleMissing()
    {
        var findings = _rule.Evaluate(SeoRuleFixtures.Input(
        [
            SeoRuleFixtures.Page("https://cliente.example/", title: null),
        ]));

        findings.Should().Contain(finding =>
            finding.Code == SeoFindingCodes.TitleMissing
            && finding.Severity == SiteFindingSeverity.High);
    }

    /// <summary>
    /// Title acima de 60 caracteres vira Seo.TitleTooLong.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoTitleLongo_DeveEmitirTitleTooLong()
    {
        var title = new string('a', 61);
        var findings = _rule.Evaluate(SeoRuleFixtures.Input(
        [
            SeoRuleFixtures.Page("https://cliente.example/", title: title),
        ]));

        findings.Should().Contain(finding => finding.Code == SeoFindingCodes.TitleTooLong);
        findings.Should().NotContain(finding => finding.Code == SeoFindingCodes.TitleMissing);
    }

    /// <summary>
    /// Title repetido em duas páginas vira Seo.TitleDuplicate em cada URL.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoTitleDuplicado_DeveEmitirTitleDuplicate()
    {
        var findings = _rule.Evaluate(SeoRuleFixtures.Input(
        [
            SeoRuleFixtures.Page("https://cliente.example/", title: "Mesmo title"),
            SeoRuleFixtures.Page("https://cliente.example/sobre", title: "Mesmo title"),
        ]));

        findings.Where(finding => finding.Code == SeoFindingCodes.TitleDuplicate)
            .Select(finding => finding.Url)
            .Should().BeEquivalentTo("https://cliente.example/", "https://cliente.example/sobre");
    }

    /// <summary>
    /// Meta description ausente vira Seo.MetaDescriptionMissing.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoDescriptionAusente_DeveEmitirDescriptionMissing()
    {
        var findings = _rule.Evaluate(SeoRuleFixtures.Input(
        [
            SeoRuleFixtures.Page("https://cliente.example/", description: null),
        ]));

        findings.Should().Contain(finding => finding.Code == SeoFindingCodes.MetaDescriptionMissing);
    }

    /// <summary>
    /// Meta description acima de 160 vira Seo.MetaDescriptionTooLong.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoDescriptionLonga_DeveEmitirDescriptionTooLong()
    {
        var findings = _rule.Evaluate(SeoRuleFixtures.Input(
        [
            SeoRuleFixtures.Page("https://cliente.example/", description: new string('b', 161)),
        ]));

        findings.Should().Contain(finding => finding.Code == SeoFindingCodes.MetaDescriptionTooLong);
    }

    /// <summary>
    /// Description duplicada vira Seo.MetaDescriptionDuplicate.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoDescriptionDuplicada_DeveEmitirDescriptionDuplicate()
    {
        var findings = _rule.Evaluate(SeoRuleFixtures.Input(
        [
            SeoRuleFixtures.Page("https://cliente.example/", description: "igual"),
            SeoRuleFixtures.Page("https://cliente.example/sobre", description: "igual"),
        ]));

        findings.Count(finding => finding.Code == SeoFindingCodes.MetaDescriptionDuplicate).Should().Be(2);
    }

    /// <summary>
    /// Página sem h1 vira Seo.H1Missing.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoSemH1_DeveEmitirH1Missing()
    {
        var findings = _rule.Evaluate(SeoRuleFixtures.Input(
        [
            SeoRuleFixtures.Page("https://cliente.example/", h1: []),
        ]));

        findings.Should().Contain(finding =>
            finding.Code == SeoFindingCodes.H1Missing
            && finding.Severity == SiteFindingSeverity.High);
    }

    /// <summary>
    /// Mais de um h1 vira Seo.H1Multiple.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoVariosH1_DeveEmitirH1Multiple()
    {
        var findings = _rule.Evaluate(SeoRuleFixtures.Input(
        [
            SeoRuleFixtures.Page("https://cliente.example/", h1: ["Um", "Dois"]),
        ]));

        findings.Should().Contain(finding => finding.Code == SeoFindingCodes.H1Multiple);
        findings.Should().NotContain(finding => finding.Code == SeoFindingCodes.H1Missing);
    }

    /// <summary>
    /// Página 500 não entra nas regras de metadados.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoPagina500_NaoDeveEmitirTitleMissing()
    {
        var findings = _rule.Evaluate(SeoRuleFixtures.Input(
        [
            SeoRuleFixtures.Page("https://cliente.example/", status: 500, title: null, h1: []),
        ]));

        findings.Should().BeEmpty();
    }

    /// <summary>
    /// Página limpa não emite achado de metadados.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoMetadadosValidos_NaoDeveEmitirAchado()
    {
        var findings = _rule.Evaluate(SeoRuleFixtures.Input(
        [
            SeoRuleFixtures.Page("https://cliente.example/"),
        ]));

        findings.Should().BeEmpty();
    }
}
