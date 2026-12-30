using FluentAssertions;
using SiteIntelligence.Application.Geo.Rules;
using SiteIntelligence.Domain.Reports;

namespace UnitTests.Backend.SiteIntelligence.Application.Geo;

/// <summary>
/// Testes da regra pura de crawlers de IA (subfase 4.1.2).
/// </summary>
public sealed class AiCrawlerGeoRuleTests
{
    private readonly AiCrawlerGeoRule _rule = new();

    /// <summary>
    /// Cada bot bloqueado vira Geo.AiCrawlerBlocked com severidade Info.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoBotBloqueado_DeveEmitirInfoPorBot()
    {
        var findings = _rule.Evaluate(GeoRuleFixtures.Input(
            [GeoRuleFixtures.Page("https://cliente.example/")],
            robotsTxt: """
                User-agent: GPTBot
                Disallow: /
                User-agent: ClaudeBot
                Disallow: /
                """));

        findings.Should().HaveCount(2);
        findings.Should().OnlyContain(finding =>
            finding.Code == GeoFindingCodes.AiCrawlerBlocked
            && finding.Severity == SiteFindingSeverity.Info);
        findings.Should().Contain(finding => finding.Evidence.Contains("GPTBot", StringComparison.Ordinal));
        findings.Should().Contain(finding => finding.Evidence.Contains("ClaudeBot", StringComparison.Ordinal));
        findings.Should().OnlyContain(finding =>
            !finding.Recommendation.Contains("liberar todos", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// robots.txt ausente libera todos os crawlers de IA.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoRobotsAusente_NaoDeveEmitirAchado()
    {
        var findings = _rule.Evaluate(GeoRuleFixtures.Input(
            [GeoRuleFixtures.Page("https://cliente.example/")],
            robotsTxt: null));

        findings.Should().BeEmpty();
    }

    /// <summary>
    /// Disallow vazio não bloqueia os bots.
    /// </summary>
    [Fact]
    public void Evaluate_QuandoRobotsLibera_NaoDeveEmitirAchado()
    {
        var findings = _rule.Evaluate(GeoRuleFixtures.Input(
            [GeoRuleFixtures.Page("https://cliente.example/")]));

        findings.Should().BeEmpty();
    }
}
