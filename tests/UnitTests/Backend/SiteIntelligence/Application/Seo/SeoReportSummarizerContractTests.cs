using FluentAssertions;
using SiteIntelligence.Application.Seo;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;

namespace UnitTests.Backend.SiteIntelligence.Application.Seo;

/// <summary>
/// Contrato da síntese SEO: sanitização de ações e recusa de código inventado (Subfase 3.1).
/// </summary>
public sealed class SeoReportSummarizerContractTests
{
    /// <summary>
    /// Ação cujo código não está na lista de achados é descartada e não vira achado.
    /// </summary>
    [Fact]
    public void Sanitize_QuandoCodigoInventado_DeveDescartarAcao()
    {
        var draft = new SeoReportSynthesisDraft(
            "A home precisa de title.",
            [
                new SeoReportActionDraft("Seo.TitleMissing", "Low", "High"),
                new SeoReportActionDraft("Seo.InventedByModel", "Low", "High"),
            ],
            LanguageTokens: 80);

        var result = SeoReportSynthesisSanitizer.Sanitize(draft, ["Seo.TitleMissing"]);

        result.IsSuccess.Should().BeTrue();
        result.Value.Summary.Should().Be("A home precisa de title.");
        result.Value.Actions.Should().ContainSingle(action => action.FindingCode == "Seo.TitleMissing");
        result.Value.Actions.Should().NotContain(action => action.FindingCode == "Seo.InventedByModel");
        result.Value.LanguageTokens.Should().Be(80);
    }

    /// <summary>
    /// Esforço ou impacto fora de Low, Medium e High descarta só aquela ação.
    /// </summary>
    [Fact]
    public void Sanitize_QuandoNivelInvalido_DeveDescartarAcao()
    {
        var draft = new SeoReportSynthesisDraft(
            "Corrigir metadados.",
            [
                new SeoReportActionDraft("Seo.TitleMissing", "Urgent", "High"),
                new SeoReportActionDraft("Seo.H1Missing", "Medium", "Low"),
            ],
            LanguageTokens: 40);

        var result = SeoReportSynthesisSanitizer.Sanitize(draft, ["Seo.TitleMissing", "Seo.H1Missing"]);

        result.IsSuccess.Should().BeTrue();
        result.Value.Actions.Should().ContainSingle(action => action.FindingCode == "Seo.H1Missing");
        result.Value.Actions[0].Effort.Should().Be(SiteReportActionLevel.Medium);
        result.Value.Actions[0].Impact.Should().Be(SiteReportActionLevel.Low);
    }

    /// <summary>
    /// Sumário vazio depois do filtro trata a síntese como indisponível.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Sanitize_QuandoSumarioVazio_DeveRetornarSummaryUnavailable(string? summary)
    {
        var draft = new SeoReportSynthesisDraft(
            summary,
            [new SeoReportActionDraft("Seo.TitleMissing", "Low", "High")],
            LanguageTokens: 12);

        var result = SeoReportSynthesisSanitizer.Sanitize(draft, ["Seo.TitleMissing"]);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.SummaryUnavailable.Code);
    }

    /// <summary>
    /// Segunda ação do mesmo código presente é descartada.
    /// </summary>
    [Fact]
    public void Sanitize_QuandoCodigoRepetido_DeveManterUmaAcao()
    {
        var draft = new SeoReportSynthesisDraft(
            "Dois planos para o mesmo achado.",
            [
                new SeoReportActionDraft("Seo.TitleMissing", "Low", "High"),
                new SeoReportActionDraft("Seo.TitleMissing", "High", "Low"),
            ],
            LanguageTokens: 20);

        var result = SeoReportSynthesisSanitizer.Sanitize(draft, ["Seo.TitleMissing"]);

        result.IsSuccess.Should().BeTrue();
        result.Value.Actions.Should().ContainSingle();
        result.Value.Actions[0].Effort.Should().Be(SiteReportActionLevel.Low);
    }

    /// <summary>
    /// Tokens acima da reserva da corrida Seo são limitados a 8000.
    /// </summary>
    [Fact]
    public void Sanitize_QuandoTokensAcimaDaReserva_DeveLimitar()
    {
        var draft = new SeoReportSynthesisDraft("Sumário válido.", [], LanguageTokens: 12_000);

        var result = SeoReportSynthesisSanitizer.Sanitize(draft, []);

        result.IsSuccess.Should().BeTrue();
        result.Value.LanguageTokens.Should().Be(SiteIntelligenceLimits.MaxSynthesisLanguageTokens);
    }

    /// <summary>
    /// O pedido da porta carrega só achados e metadados do dossiê.
    /// </summary>
    [Fact]
    public void Request_DeveExporSomenteAchadosOfertaEPraca()
    {
        var request = new SeoReportSummaryRequest(
            [
                new SeoReportFindingSnapshot(
                    "Seo.TitleMissing",
                    "High",
                    "https://cliente.example/",
                    "A home não declara a tag title.",
                    "Incluir um title único."),
            ],
            "Consulta inicial",
            "BR",
            "Sao Paulo");

        request.Findings.Should().ContainSingle();
        request.Offer.Should().Be("Consulta inicial");
        request.MarketCountry.Should().Be("BR");
        request.MarketCity.Should().Be("Sao Paulo");
        request.GetType().GetProperties().Select(property => property.Name)
            .Should().BeEquivalentTo("Findings", "Offer", "MarketCountry", "MarketCity");
    }
}
