using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using NSubstitute;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Application.Geo;
using SiteIntelligence.Application.Reports;
using SiteIntelligence.Application.Reports.Commands.BuildGeoReport;
using SiteIntelligence.Application.Seo;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;
using SiteIntelligence.Infrastructure.Seo;

namespace UnitTests.Backend.SiteIntelligence.Application;

/// <summary>
/// Testes do comando que monta o relatório GEO a partir do snapshot reutilizado ou de um crawl novo (Subfase 4.2).
/// </summary>
public sealed class BuildGeoReportCommandTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly Guid RunId = Guid.Parse("3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910");
    private const string SeedUrl = "https://cliente.example/";

    private readonly InMemorySiteReportRepository _reports = new();
    private readonly ISiteIntelligenceUnitOfWork _unitOfWork = Substitute.For<ISiteIntelligenceUnitOfWork>();
    private readonly ISiteCrawler _crawler = Substitute.For<ISiteCrawler>();
    private readonly IGeoReportSummarizer _summarizer = Substitute.For<IGeoReportSummarizer>();
    private readonly FakeSiteCrawlSnapshotStore _snapshots = new();

    /// <summary>
    /// Inicializa o commit em memória e a síntese indisponível por padrão.
    /// </summary>
    public BuildGeoReportCommandTests()
    {
        _unitOfWork.CommitAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(1));
        _summarizer.SummarizeAsync(Arg.Any<GeoReportSummaryRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result<SeoReportSynthesisDraft>.Failure(SiteIntelligenceErrors.SummaryUnavailable));
        _snapshots.UtcNow = new DateTime(2026, 12, 28, 18, 0, 0, DateTimeKind.Utc);
    }

    /// <summary>
    /// Snapshot SEO com menos de 24 horas e a mesma semente não chama o crawler.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoSnapshotSeoRecente_NaoDeveCrawlear()
    {
        _snapshots.Seed(WorkspaceId, SnapshotWithoutLlmsTxt(), _snapshots.UtcNow.AddHours(-2));
        var handler = CreateHandler();

        var result = await handler.Handle(
            new BuildGeoReportCommand(WorkspaceId, RunId, SeedUrl, "Clinica", "Consulta inicial"),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.CrawlPerformed.Should().BeFalse();
        result.Value.Report.Kind.Should().Be(SiteReportKind.Geo);
        result.Value.Report.CrawlRan.Should().BeTrue();
        result.Value.Report.Findings.Should().Contain(finding => finding.Code == GeoFindingCodes.LlmsTxtMissing);
        result.Value.Report.SpeedStatus.Should().Be(SiteSpeedStatus.NotMeasured);
        await _crawler.DidNotReceive().CrawlAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Snapshot com 24 horas ou mais dispara o crawler.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoSnapshotExpirado_DeveCrawlear()
    {
        _snapshots.Seed(WorkspaceId, SnapshotWithoutLlmsTxt(), _snapshots.UtcNow.AddHours(-24));
        _crawler.CrawlAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>())
            .Returns(Result<SiteCrawlSnapshot>.Success(SnapshotWithoutLlmsTxt()));
        var handler = CreateHandler();

        var result = await handler.Handle(
            new BuildGeoReportCommand(WorkspaceId, RunId, SeedUrl, "Clinica", "Consulta inicial"),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.CrawlPerformed.Should().BeTrue();
        await _crawler.Received(1).CrawlAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>());
        _snapshots.SaveCount.Should().Be(1);
    }

    /// <summary>
    /// Semente diferente da do snapshot dispara o crawler.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoSementeDiferente_DeveCrawlear()
    {
        _snapshots.Seed(WorkspaceId, SnapshotWithoutLlmsTxt(), _snapshots.UtcNow.AddHours(-1));
        _crawler.CrawlAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>())
            .Returns(Result<SiteCrawlSnapshot>.Success(SnapshotWithoutLlmsTxt("https://cliente.example/outra")));
        var handler = CreateHandler();

        var result = await handler.Handle(
            new BuildGeoReportCommand(WorkspaceId, RunId, "https://cliente.example/outra", "Clinica", null),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.CrawlPerformed.Should().BeTrue();
        await _crawler.Received(1).CrawlAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Sem snapshot o comando crawleia e grava o relatório GEO.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoSemSnapshot_DeveCrawlearEGravar()
    {
        _crawler.CrawlAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>())
            .Returns(Result<SiteCrawlSnapshot>.Success(SnapshotWithoutLlmsTxt()));
        var handler = CreateHandler();

        var result = await handler.Handle(
            new BuildGeoReportCommand(WorkspaceId, RunId, SeedUrl, "Clinica Aurora", "Consulta inicial"),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.CrawlPerformed.Should().BeTrue();
        result.Value.Report.Findings.Should().Contain(finding => finding.Code == GeoFindingCodes.LlmsTxtMissing);
        result.Value.Report.Warnings.Should().Contain(SiteIntelligenceErrors.SummaryUnavailable.Code);
        _reports.Items.Should().ContainSingle(report => report.Kind == SiteReportKind.Geo);
    }

    /// <summary>
    /// Host sem resposta falha a corrida e não grava relatório.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoUrlUnreachable_DeveFalharSemGravar()
    {
        _crawler.CrawlAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>())
            .Returns(Result<SiteCrawlSnapshot>.Failure(SiteIntelligenceErrors.UrlUnreachable));
        var handler = CreateHandler();

        var result = await handler.Handle(
            new BuildGeoReportCommand(WorkspaceId, RunId, SeedUrl, null, null),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.UrlUnreachable.Code);
        _reports.Items.Should().BeEmpty();
    }

    /// <summary>
    /// Segunda chamada com o mesmo RunId devolve o mesmo relatório sem novo crawl.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoMesmoRunId_DeveSerIdempotente()
    {
        _crawler.CrawlAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>())
            .Returns(Result<SiteCrawlSnapshot>.Success(SnapshotWithoutLlmsTxt()));
        var handler = CreateHandler();
        var command = new BuildGeoReportCommand(WorkspaceId, RunId, SeedUrl, "Clinica", "Consulta inicial");

        var first = await handler.Handle(command, CancellationToken.None);
        var second = await handler.Handle(command, CancellationToken.None);

        first.IsSuccess.Should().BeTrue();
        second.IsSuccess.Should().BeTrue();
        second.Value.Report.Id.Should().Be(first.Value.Report.Id);
        second.Value.CrawlPerformed.Should().BeFalse();
        _reports.Items.Should().ContainSingle();
        await _crawler.Received(1).CrawlAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>());
        await _summarizer.Received(1).SummarizeAsync(Arg.Any<GeoReportSummaryRequest>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Síntese válida grava sumário e descarta código inventado.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoSinteseOk_DeveGravarSumarioEAcoes()
    {
        _crawler.CrawlAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>())
            .Returns(Result<SiteCrawlSnapshot>.Success(SnapshotWithoutLlmsTxt()));
        _summarizer.SummarizeAsync(Arg.Any<GeoReportSummaryRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result<SeoReportSynthesisDraft>.Success(new SeoReportSynthesisDraft(
                "O site ainda não publica llms.txt.",
                [
                    new SeoReportActionDraft("Geo.LlmsTxtMissing", "Low", "High"),
                    new SeoReportActionDraft("Geo.InventedByModel", "Low", "High"),
                ],
                88)));
        var handler = CreateHandler();

        var result = await handler.Handle(
            new BuildGeoReportCommand(WorkspaceId, RunId, SeedUrl, "Clinica", "Consulta inicial", "BR", "Sao Paulo"),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Report.Summary.Should().Be("O site ainda não publica llms.txt.");
        result.Value.Report.Actions.Should().ContainSingle(action => action.FindingCode == "Geo.LlmsTxtMissing");
        result.Value.Report.Actions.Should().NotContain(action => action.FindingCode == "Geo.InventedByModel");
        result.Value.Report.SynthesisLanguageTokens.Should().Be(88);
        await _summarizer.Received(1).SummarizeAsync(
            Arg.Is<GeoReportSummaryRequest>(request =>
                request.Offer == "Consulta inicial"
                && request.MarketCountry == "BR"
                && request.Findings.Any(finding => finding.Code == GeoFindingCodes.LlmsTxtMissing)
                && request.Findings.All(finding => finding.Evidence.Contains("<html", StringComparison.Ordinal) == false)),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Falha do modelo ainda grava o relatório determinístico com o aviso de síntese.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoSinteseFalha_DeveGravarRelatorioComAviso()
    {
        _crawler.CrawlAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>())
            .Returns(Result<SiteCrawlSnapshot>.Success(SnapshotWithoutLlmsTxt()));
        var handler = CreateHandler();

        var result = await handler.Handle(
            new BuildGeoReportCommand(WorkspaceId, RunId, SeedUrl, "Clinica", "Consulta inicial"),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Report.Summary.Should().BeNull();
        result.Value.Report.Warnings.Should().Contain(SiteIntelligenceErrors.SummaryUnavailable.Code);
        result.Value.Report.Findings.Should().Contain(finding => finding.Code == GeoFindingCodes.LlmsTxtMissing);
        result.Value.Report.SpeedStatus.Should().Be(SiteSpeedStatus.NotMeasured);
    }

    /// <summary>
    /// Workspace vazio devolve Site.WorkspaceRequired sem crawl.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoWorkspaceVazio_DeveRetornarWorkspaceRequired()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            new BuildGeoReportCommand(Guid.Empty, RunId, SeedUrl, null, null),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.WorkspaceRequired.Code);
        await _crawler.DidNotReceive().CrawlAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>());
    }

    private BuildGeoReportCommandHandler CreateHandler()
    {
        var evaluator = new GeoFindingEvaluator(new AngleSharpHtmlPageExtractor());
        var store = new SiteReportStore(_reports, _unitOfWork);
        return new BuildGeoReportCommandHandler(_crawler, evaluator, store, _summarizer, _snapshots);
    }

    private static SiteCrawlSnapshot SnapshotWithoutLlmsTxt(string seedUrl = SeedUrl) =>
        new(
            seedUrl,
            [
                new SiteCrawledPage(
                    seedUrl,
                    200,
                    "text/html",
                    """
                    <html>
                      <head>
                        <title>Clinica Aurora</title>
                        <meta name="description" content="Consultoria de marketing digital para clinicas." />
                      </head>
                      <body>
                        <h1>Clinica Aurora</h1>
                        <p>Consultoria de marketing digital para clinicas com captacao de leads e atendimento consultivo para a praca local, com texto suficiente para a auditoria.</p>
                      </body>
                    </html>
                    """,
                    true),
            ],
            "User-agent: *\nDisallow:",
            "<urlset><url><loc>https://cliente.example/</loc></url></urlset>",
            [],
            1,
            false,
            null);
}
