using Agents.Application.Proposals;
using Agents.Domain;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using SiteIntelligence.Domain.Reports;
using UnitTests.Backend.SiteIntelligence.Application;
using WebApi.AgentsRuns;

namespace UnitTests.Backend.HostAgents;

/// <summary>
/// Testes do gate GEO: relatório existente, kind Geo e crawl medido (Subfase 4.2).
/// </summary>
public sealed class GeoProposalGateTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly Guid RunId = Guid.Parse("3fa85f64-5717-4562-b3fc-2c963f66afa6");

    /// <summary>
    /// Schema errado, JSON inválido ou kind Seo devolve Agents.ProposalInvalid.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("""{"schema":"siteintel.report.v1","reportId":"3fa85f64-5717-4562-b3fc-2c963f66afa6","kind":"Seo"}""")]
    [InlineData("""{"schema":"siteintel.report.v1","kind":"Geo"}""")]
    public async Task EvaluateAsync_QuandoPayloadForaDoContrato_DeveRetornarProposalInvalid(string? payloadJson)
    {
        var gate = CreateGate(out _);

        var result = await gate.EvaluateAsync(payloadJson!, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.ProposalInvalid.Code);
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    /// <summary>
    /// Relatório SEO, descartado ou stub sem crawl não passa no gate GEO.
    /// </summary>
    [Fact]
    public async Task EvaluateAsync_QuandoRelatorioNaoEGeoCrawled_DeveRetornarProposalInvalid()
    {
        var seo = SiteReport.Create(WorkspaceId, SiteReportKind.Seo, RunId, 1, true, []).Value;
        var discarded = CrawledGeo([]);
        discarded.MarkDiscarded().IsSuccess.Should().BeTrue();
        var stub = SiteReport.Create(WorkspaceId, SiteReportKind.Geo, RunId, 0, false, []).Value;

        foreach (var report in new[] { seo, discarded, stub })
        {
            var gate = CreateGate(out var reports);
            reports.Items.Add(report);

            var result = await gate.EvaluateAsync(Payload(report.Id), CancellationToken.None);

            result.IsFailure.Should().BeTrue();
            result.Error.Code.Should().Be(AgentsErrors.ProposalInvalid.Code);
        }
    }

    /// <summary>
    /// Site limpo com crawl GEO é aceito, inclusive sem síntese.
    /// </summary>
    [Fact]
    public async Task EvaluateAsync_QuandoGeoCrawledLimpo_DeveAceitarDocumento()
    {
        var report = CrawledGeo([]);
        report.MarkSummaryUnavailable().IsSuccess.Should().BeTrue();
        var gate = CreateGate(out var reports);
        reports.Items.Add(report);
        var payload = Payload(report.Id);

        var result = await gate.EvaluateAsync($"  {payload}  ", CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.PayloadJson.Should().Be(payload);
        report.Status.Should().Be(SiteReportStatus.Recorded);
    }

    /// <summary>
    /// Achado Geo.LlmsTxtMissing também passa quando o crawl rodou.
    /// </summary>
    [Fact]
    public async Task EvaluateAsync_QuandoHaLlmsTxtMissing_DeveAceitarDocumento()
    {
        var finding = SiteFinding.Create(
            GeoFindingCodes.LlmsTxtMissing,
            SiteFindingSeverity.Medium,
            "https://cliente.example/",
            "O arquivo llms.txt não foi encontrado na raiz do site.",
            "Publicar llms.txt na raiz descrevendo a marca e a oferta.").Value;
        var report = CrawledGeo([finding]);
        var gate = CreateGate(out var reports);
        reports.Items.Add(report);

        var result = await gate.EvaluateAsync(Payload(report.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeOfType<ProposalDocument>();
    }

    private static GeoProposalGate CreateGate(out InMemorySiteReportRepository reports)
    {
        reports = new InMemorySiteReportRepository();
        return new GeoProposalGate(reports);
    }

    private static SiteReport CrawledGeo(IReadOnlyList<SiteFinding> findings) =>
        SiteReport.Create(WorkspaceId, SiteReportKind.Geo, RunId, 1, true, findings).Value;

    private static string Payload(Guid reportId) =>
        $$"""{"schema":"siteintel.report.v1","reportId":"{{reportId:D}}","kind":"Geo"}""";
}
