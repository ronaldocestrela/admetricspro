using Agents.Application.Proposals;
using Agents.Domain;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using SiteIntelligence.Domain.Reports;
using UnitTests.Backend.SiteIntelligence.Application;
using WebApi.AgentsRuns;

namespace UnitTests.Backend.HostAgents;

/// <summary>
/// Testes do gate SEO: relatório existente e seção de indexação medida (Subfase 3.2).
/// </summary>
public sealed class SeoProposalGateTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly Guid RunId = Guid.Parse("3fa85f64-5717-4562-b3fc-2c963f66afa6");

    /// <summary>
    /// Schema errado, JSON inválido ou reportId ausente devolve Agents.ProposalInvalid.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("""{"schema":"agents.fake.v1","reportId":"3fa85f64-5717-4562-b3fc-2c963f66afa6","kind":"Seo"}""")]
    [InlineData("""{"schema":"siteintel.report.v1","kind":"Seo"}""")]
    [InlineData("""{"schema":"siteintel.report.v1","reportId":"nao-e-guid","kind":"Seo"}""")]
    [InlineData("""{"schema":"siteintel.report.v1","reportId":"3fa85f64-5717-4562-b3fc-2c963f66afa6","kind":"Geo"}""")]
    public async Task EvaluateAsync_QuandoPayloadForaDoContrato_DeveRetornarProposalInvalid(string? payloadJson)
    {
        var gate = CreateGate(out _);

        var result = await gate.EvaluateAsync(payloadJson!, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.ProposalInvalid.Code);
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    /// <summary>
    /// Relatório inexistente devolve Agents.ProposalInvalid.
    /// </summary>
    [Fact]
    public async Task EvaluateAsync_QuandoRelatorioInexistente_DeveRetornarProposalInvalid()
    {
        var gate = CreateGate(out _);

        var result = await gate.EvaluateAsync(Payload(Guid.NewGuid()), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.ProposalInvalid.Code);
    }

    /// <summary>
    /// Relatório GEO, descartado ou stub sem crawl não passa no gate SEO.
    /// </summary>
    [Fact]
    public async Task EvaluateAsync_QuandoRelatorioNaoESeoCrawled_DeveRetornarProposalInvalid()
    {
        var geo = SiteReport.Create(WorkspaceId, SiteReportKind.Geo, RunId, 1, true, []).Value;
        var discarded = CrawledSeo([]);
        discarded.MarkDiscarded().IsSuccess.Should().BeTrue();
        var stub = SiteReport.Create(WorkspaceId, SiteReportKind.Seo, RunId, 0, false, []).Value;

        foreach (var report in new[] { geo, discarded, stub })
        {
            var gate = CreateGate(out var reports);
            reports.Items.Add(report);

            var result = await gate.EvaluateAsync(Payload(report.Id), CancellationToken.None);

            result.IsFailure.Should().BeTrue();
            result.Error.Code.Should().Be(AgentsErrors.ProposalInvalid.Code);
        }
    }

    /// <summary>
    /// Site limpo com crawl e indexação medida é aceito, inclusive sem síntese.
    /// </summary>
    [Fact]
    public async Task EvaluateAsync_QuandoSeoCrawledLimpo_DeveAceitarDocumento()
    {
        var report = CrawledSeo([]);
        report.MarkSummaryUnavailable().IsSuccess.Should().BeTrue();
        var gate = CreateGate(out var reports);
        reports.Items.Add(report);
        var payload = Payload(report.Id);

        var result = await gate.EvaluateAsync($"  {payload}  ", CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.PayloadJson.Should().Be(payload);
        report.Status.Should().Be(SiteReportStatus.Recorded);
        report.Warnings.Should().Contain("Site.SummaryUnavailable");
    }

    /// <summary>
    /// Achado de indexação também satisfaz o gate.
    /// </summary>
    [Fact]
    public async Task EvaluateAsync_QuandoHaAchadoDeIndexacao_DeveAceitarDocumento()
    {
        var finding = SiteFinding.Create(
            SeoFindingCodes.CanonicalMissing,
            SiteFindingSeverity.Medium,
            "https://cliente.example/",
            "A página não declara link rel=canonical.",
            "Incluir canonical absoluto apontando para a URL preferida no mesmo host.").Value;
        var report = CrawledSeo([finding]);
        var gate = CreateGate(out var reports);
        reports.Items.Add(report);

        var result = await gate.EvaluateAsync(Payload(report.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeOfType<ProposalDocument>();
    }

    private static SeoProposalGate CreateGate(out InMemorySiteReportRepository reports)
    {
        reports = new InMemorySiteReportRepository();
        return new SeoProposalGate(reports);
    }

    private static SiteReport CrawledSeo(IReadOnlyList<SiteFinding> findings) =>
        SiteReport.Create(WorkspaceId, SiteReportKind.Seo, RunId, 1, true, findings).Value;

    private static string Payload(Guid reportId) =>
        $$"""{"schema":"siteintel.report.v1","reportId":"{{reportId:D}}","kind":"Seo"}""";
}
