using FluentAssertions;
using SiteIntelligence.Application.Reports;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;
using SiteIntelligence.Infrastructure.Reports;
using Xunit;

namespace UnitTests.Backend.SiteIntelligence.Infrastructure;

/// <summary>
/// Testes do template HTML e do gerador PeachPDF do relatório de site (Subfase 3.3).
/// </summary>
public sealed class SiteReportPdfGeneratorTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");

    /// <summary>
    /// O HTML do módulo lista achados, velocidade não medida e o aviso de síntese, com escape.
    /// </summary>
    [Fact]
    public void Render_DeveEscaparEvidenciaEExibirNotMeasuredEAvisoDeSintese()
    {
        var model = SiteReportPdfModel.From(CreateReport(
            summaryUnavailable: true,
            evidence: "A home usa <script>alert(1)</script> no title."));

        var html = SiteReportHtmlTemplate.Render(model);

        html.Should().Contain("NotMeasured");
        html.Should().Contain("Site.SummaryUnavailable");
        html.Should().Contain("Seo.TitleMissing");
        html.Should().Contain("&lt;script&gt;alert(1)&lt;/script&gt;");
        html.Should().NotContain("<script>alert(1)</script>");
        html.Should().NotContain("admetricspro-reports");
        html.Should().NotContain("minio");
    }

    /// <summary>
    /// O PDF GEO omite a seção de velocidade.
    /// </summary>
    [Fact]
    public void Render_QuandoKindGeo_NaoDeveExibirVelocidade()
    {
        var finding = SiteFinding.Create(
            GeoFindingCodes.LlmsTxtMissing,
            SiteFindingSeverity.Medium,
            "https://cliente.example/",
            "O arquivo llms.txt não foi encontrado na raiz do site.",
            "Publicar llms.txt na raiz descrevendo a marca e a oferta.").Value;
        var report = SiteReport.Create(WorkspaceId, SiteReportKind.Geo, Guid.NewGuid(), 1, true, [finding]).Value;
        var html = SiteReportHtmlTemplate.Render(SiteReportPdfModel.From(report));

        html.Should().Contain("Relatório Geo");
        html.Should().Contain("Geo.LlmsTxtMissing");
        html.Should().NotContain("Velocidade");
        html.Should().NotContain("NotMeasured");
        html.Should().NotContain("admetricspro-reports");
    }

    /// <summary>
    /// PeachPDF converte o HTML do template em bytes com cabeçalho PDF.
    /// </summary>
    [Fact]
    public async Task GenerateAsync_DeveDevolverBytesComCabecalhoPdf()
    {
        var generator = new PeachPdfSiteReportPdfGenerator();
        var model = SiteReportPdfModel.From(CreateReport(summaryUnavailable: false, evidence: "A home não declara a tag title."));

        var result = await generator.GenerateAsync(model, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeEmpty();
        result.Value[0].Should().Be(0x25);
        result.Value[1].Should().Be(0x50);
        result.Value[2].Should().Be(0x44);
        result.Value[3].Should().Be(0x46);
    }

    /// <summary>
    /// Modelo nulo falha com Site.PdfRenderFailed.
    /// </summary>
    [Fact]
    public async Task GenerateAsync_QuandoModeloNulo_DeveRetornarPdfRenderFailed()
    {
        var generator = new PeachPdfSiteReportPdfGenerator();

        var result = await generator.GenerateAsync(null!, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.PdfRenderFailed.Code);
    }

    private static SiteReport CreateReport(bool summaryUnavailable, string evidence)
    {
        var finding = SiteFinding.Create(
            SeoFindingCodes.TitleMissing,
            SiteFindingSeverity.High,
            "https://cliente.example/",
            evidence,
            "Incluir um title único com até 60 caracteres.").Value;
        var report = SiteReport.Create(WorkspaceId, SiteReportKind.Seo, Guid.NewGuid(), 1, true, [finding]).Value;
        if (summaryUnavailable)
        {
            report.MarkSummaryUnavailable().IsSuccess.Should().BeTrue();
        }
        else
        {
            var action = SiteReportAction.Create(
                SeoFindingCodes.TitleMissing,
                SiteReportActionLevel.Low,
                SiteReportActionLevel.High).Value;
            report.ApplySynthesis("A home perde indexação por title ausente.", [action], 8).IsSuccess.Should().BeTrue();
        }

        return report;
    }
}
