using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using NSubstitute;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Application.Reports;
using SiteIntelligence.Application.Reports.Commands.BuildSeoReport;
using SiteIntelligence.Application.Seo;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;
using SiteIntelligence.Infrastructure.Seo;

namespace UnitTests.Backend.SiteIntelligence.Application;

/// <summary>
/// Testes do comando que monta o relatório SEO determinístico a partir do crawl (Subfase 2.3).
/// </summary>
public sealed class BuildSeoReportCommandTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly Guid RunId = Guid.Parse("3f1c2a4e-8b7d-4e1a-9c2f-6d5e4b3a2910");
    private const string SeedUrl = "https://cliente.example/";

    private readonly InMemorySiteReportRepository _reports = new();
    private readonly ISiteIntelligenceUnitOfWork _unitOfWork = Substitute.For<ISiteIntelligenceUnitOfWork>();
    private readonly ISiteCrawler _crawler = Substitute.For<ISiteCrawler>();
    private readonly ISeoReportSummarizer _summarizer = Substitute.For<ISeoReportSummarizer>();
    private readonly FakeSiteCrawlSnapshotStore _snapshots = new();

    /// <summary>
    /// Inicializa o commit em memória.
    /// </summary>
    public BuildSeoReportCommandTests()
    {
        _unitOfWork.CommitAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(1));
        _summarizer.SummarizeAsync(Arg.Any<SeoReportSummaryRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result<SeoReportSynthesisDraft>.Failure(SiteIntelligenceErrors.SummaryUnavailable));
    }

    /// <summary>
    /// Fixture sem title grava relatório Seo com crawl, achado e status Recorded.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoFixtureSemTitle_DeveGravarRelatorioComAchado()
    {
        _crawler.CrawlAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>())
            .Returns(Result<SiteCrawlSnapshot>.Success(SnapshotWithoutTitle()));
        var handler = CreateHandler();

        var result = await handler.Handle(
            new BuildSeoReportCommand(WorkspaceId, RunId, SeedUrl, "Clinica"),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Kind.Should().Be(SiteReportKind.Seo);
        result.Value.WorkspaceId.Should().Be(WorkspaceId);
        result.Value.RunId.Should().Be(RunId);
        result.Value.Status.Should().Be(SiteReportStatus.Recorded);
        result.Value.CrawlRan.Should().BeTrue();
        result.Value.PagesCrawled.Should().BeGreaterThanOrEqualTo(1);
        result.Value.Findings.Should().Contain(finding => finding.Code == SeoFindingCodes.TitleMissing);
        result.Value.SpeedStatus.Should().Be(SiteSpeedStatus.NotMeasured);
        result.Value.SpeedReason.Should().Be(SiteSpeedNotMeasuredReason.MissingApiKey);
        _reports.Items.Should().ContainSingle(report => report.Id == result.Value.Id);
        await _unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
        await _crawler.Received(1).CrawlAsync(
            Arg.Is<Uri>(uri => uri.ToString() == SeedUrl),
            Arg.Any<CancellationToken>());
        _snapshots.SaveCount.Should().Be(1);
    }

    /// <summary>
    /// Falha ao persistir o snapshot não impede o relatório SEO.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoSnapshotFalha_DeveGravarRelatorioMesmoAssim()
    {
        _snapshots.FailSave = true;
        _crawler.CrawlAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>())
            .Returns(Result<SiteCrawlSnapshot>.Success(CleanSnapshot()));
        var handler = CreateHandler();

        var result = await handler.Handle(
            new BuildSeoReportCommand(WorkspaceId, RunId, SeedUrl, "Clinica"),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.CrawlRan.Should().BeTrue();
        _reports.Items.Should().ContainSingle();
        _snapshots.SaveCount.Should().Be(0);
    }

    /// <summary>
    /// Site limpo grava lista de achados vazia.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoSiteLimpo_DeveAceitarListaVazia()
    {
        _crawler.CrawlAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>())
            .Returns(Result<SiteCrawlSnapshot>.Success(CleanSnapshot()));
        var handler = CreateHandler();

        var result = await handler.Handle(
            new BuildSeoReportCommand(WorkspaceId, RunId, SeedUrl, "Clinica"),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Findings.Should().BeEmpty();
        result.Value.CrawlRan.Should().BeTrue();
        result.Value.PagesCrawled.Should().Be(1);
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
            new BuildSeoReportCommand(WorkspaceId, RunId, SeedUrl, null),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.UrlUnreachable.Code);
        _reports.Items.Should().BeEmpty();
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Workspace vazio devolve Site.WorkspaceRequired sem crawl.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoWorkspaceVazio_DeveRetornarWorkspaceRequired()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            new BuildSeoReportCommand(Guid.Empty, RunId, SeedUrl, null),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.WorkspaceRequired.Code);
        await _crawler.DidNotReceive().CrawlAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>());
        _reports.Items.Should().BeEmpty();
    }

    /// <summary>
    /// RunId vazio devolve Site.ReportInvalid sem crawl.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoRunIdVazio_DeveRetornarReportInvalid()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            new BuildSeoReportCommand(WorkspaceId, Guid.Empty, SeedUrl, null),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.ReportInvalid.Code);
        await _crawler.DidNotReceive().CrawlAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>());
        _reports.Items.Should().BeEmpty();
    }

    /// <summary>
    /// URL semente inválida devolve Site.SeedUrlInvalid sem crawl.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/relativo")]
    [InlineData("http://cliente.example/")]
    public async Task Handle_QuandoSeedInvalida_DeveRetornarSeedUrlInvalid(string? seedUrl)
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            new BuildSeoReportCommand(WorkspaceId, RunId, seedUrl!, null),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.SeedUrlInvalid.Code);
        await _crawler.DidNotReceive().CrawlAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>());
        _reports.Items.Should().BeEmpty();
    }

    /// <summary>
    /// Crawl sem página HTML falha Site.ReportInvalid e não grava.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoCrawlSemPaginaHtml_DeveRetornarReportInvalid()
    {
        _crawler.CrawlAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>())
            .Returns(Result<SiteCrawlSnapshot>.Success(new SiteCrawlSnapshot(
                SeedUrl,
                [],
                "User-agent: *\nDisallow:",
                null,
                [],
                0,
                false)));
        var handler = CreateHandler();

        var result = await handler.Handle(
            new BuildSeoReportCommand(WorkspaceId, RunId, SeedUrl, null),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.ReportInvalid.Code);
        _reports.Items.Should().BeEmpty();
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Segunda chamada com o mesmo RunId devolve o mesmo relatório sem novo crawl.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoMesmoRunId_DeveSerIdempotente()
    {
        _crawler.CrawlAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>())
            .Returns(Result<SiteCrawlSnapshot>.Success(SnapshotWithoutTitle()));
        var handler = CreateHandler();
        var command = new BuildSeoReportCommand(WorkspaceId, RunId, SeedUrl, "Clinica");

        var first = await handler.Handle(command, CancellationToken.None);
        var second = await handler.Handle(command, CancellationToken.None);

        first.IsSuccess.Should().BeTrue();
        second.IsSuccess.Should().BeTrue();
        second.Value.Id.Should().Be(first.Value.Id);
        _reports.Items.Should().ContainSingle();
        await _crawler.Received(1).CrawlAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Sem chave PageSpeed a seção persistida fica NotMeasured.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoSemChavePageSpeed_DevePersistirNotMeasured()
    {
        _crawler.CrawlAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>())
            .Returns(Result<SiteCrawlSnapshot>.Success(CleanSnapshot()));
        var handler = CreateHandler();

        var result = await handler.Handle(
            new BuildSeoReportCommand(WorkspaceId, RunId, SeedUrl, null),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.SpeedStatus.Should().Be(SiteSpeedStatus.NotMeasured);
        result.Value.SpeedReason.Should().Be(SiteSpeedNotMeasuredReason.MissingApiKey);
        result.Value.LcpMilliseconds.Should().BeNull();
        result.Value.InpMilliseconds.Should().BeNull();
        result.Value.Cls.Should().BeNull();
        result.Value.Warnings.Should().Contain(SiteIntelligenceErrors.SummaryUnavailable.Code);
    }

    /// <summary>
    /// Síntese válida grava sumário e ações e envia só achados e metadados do dossiê.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoSinteseOk_DeveGravarSumarioEAcoes()
    {
        _crawler.CrawlAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>())
            .Returns(Result<SiteCrawlSnapshot>.Success(SnapshotWithoutTitle()));
        _summarizer.SummarizeAsync(Arg.Any<SeoReportSummaryRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result<SeoReportSynthesisDraft>.Success(new SeoReportSynthesisDraft(
                "A home perde indexação por title ausente.",
                [
                    new SeoReportActionDraft("Seo.TitleMissing", "Low", "High"),
                    new SeoReportActionDraft("Seo.InventedByModel", "Low", "High"),
                ],
                144)));
        var handler = CreateHandler();

        var result = await handler.Handle(
            new BuildSeoReportCommand(WorkspaceId, RunId, SeedUrl, "Clinica", "Consulta inicial", "BR", "Sao Paulo"),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Summary.Should().Be("A home perde indexação por title ausente.");
        result.Value.Actions.Should().ContainSingle(action => action.FindingCode == "Seo.TitleMissing");
        result.Value.Actions.Should().NotContain(action => action.FindingCode == "Seo.InventedByModel");
        result.Value.Findings.Should().NotContain(finding => finding.Code == "Seo.InventedByModel");
        result.Value.Warnings.Should().BeEmpty();
        result.Value.SynthesisLanguageTokens.Should().Be(144);
        await _summarizer.Received(1).SummarizeAsync(
            Arg.Is<SeoReportSummaryRequest>(request =>
                request.Offer == "Consulta inicial"
                && request.MarketCountry == "BR"
                && request.MarketCity == "Sao Paulo"
                && request.Findings.Any(finding => finding.Code == SeoFindingCodes.TitleMissing)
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
            .Returns(Result<SiteCrawlSnapshot>.Success(SnapshotWithoutTitle()));
        _summarizer.SummarizeAsync(Arg.Any<SeoReportSummaryRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result<SeoReportSynthesisDraft>.Failure(SiteIntelligenceErrors.SummaryUnavailable));
        var handler = CreateHandler();

        var result = await handler.Handle(
            new BuildSeoReportCommand(WorkspaceId, RunId, SeedUrl, "Clinica", "Consulta inicial", "BR", null),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(SiteReportStatus.Recorded);
        result.Value.Findings.Should().Contain(finding => finding.Code == SeoFindingCodes.TitleMissing);
        result.Value.Summary.Should().BeNull();
        result.Value.Actions.Should().BeEmpty();
        result.Value.Warnings.Should().ContainSingle(code => code == SiteIntelligenceErrors.SummaryUnavailable.Code);
        result.Value.SynthesisLanguageTokens.Should().Be(0);
    }

    /// <summary>
    /// Segunda chamada com o mesmo RunId não chama o modelo de novo.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoMesmoRunId_NaoDeveResumirDeNovo()
    {
        _crawler.CrawlAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>())
            .Returns(Result<SiteCrawlSnapshot>.Success(SnapshotWithoutTitle()));
        _summarizer.SummarizeAsync(Arg.Any<SeoReportSummaryRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result<SeoReportSynthesisDraft>.Success(new SeoReportSynthesisDraft(
                "Sumário persistido.",
                [new SeoReportActionDraft("Seo.TitleMissing", "Low", "High")],
                90)));
        var handler = CreateHandler();
        var command = new BuildSeoReportCommand(WorkspaceId, RunId, SeedUrl, "Clinica", "Consulta inicial", "BR", "Sao Paulo");

        var first = await handler.Handle(command, CancellationToken.None);
        var second = await handler.Handle(command, CancellationToken.None);

        first.IsSuccess.Should().BeTrue();
        second.Value.Id.Should().Be(first.Value.Id);
        second.Value.Summary.Should().Be("Sumário persistido.");
        await _summarizer.Received(1).SummarizeAsync(Arg.Any<SeoReportSummaryRequest>(), Arg.Any<CancellationToken>());
        await _crawler.Received(1).CrawlAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>());
    }

    private BuildSeoReportCommandHandler CreateHandler()
    {
        var pageSpeed = Substitute.For<IPageSpeedClient>();
        pageSpeed.IsConfigured.Returns(false);
        var evaluator = new SeoFindingEvaluator(new AngleSharpHtmlPageExtractor(), pageSpeed);
        var store = new SiteReportStore(_reports, _unitOfWork);
        return new BuildSeoReportCommandHandler(_crawler, evaluator, store, _summarizer, _snapshots);
    }

    private static SiteCrawlSnapshot SnapshotWithoutTitle() =>
        new(
            SeedUrl,
            [
                new SiteCrawledPage(
                    SeedUrl,
                    200,
                    "text/html",
                    """
                    <html>
                      <head>
                        <meta name="description" content="Descricao unica da pagina de oferta com tamanho adequado." />
                        <link rel="canonical" href="https://cliente.example/" />
                        <script type="application/ld+json">{"@type":"Organization","name":"Clinica"}</script>
                      </head>
                      <body>
                        <h1>Oferta principal</h1>
                        <p>Texto visivel da pagina de oferta com mais de trezentos caracteres para cumprir o minimo configurado da regra de conteudo. O paragrafo segue com detalhes da oferta, publico e chamada para contato da clinica, sem repetir o title e sem deixar a pagina rasa demais para a auditoria deterministica de SEO.</p>
                      </body>
                    </html>
                    """,
                    true),
            ],
            "User-agent: *\nDisallow:",
            "<urlset><url><loc>https://cliente.example/</loc></url></urlset>",
            [],
            1,
            false);

    private static SiteCrawlSnapshot CleanSnapshot() =>
        new(
            SeedUrl,
            [
                new SiteCrawledPage(
                    SeedUrl,
                    200,
                    "text/html",
                    """
                    <html>
                      <head>
                        <title>Oferta principal da clinica</title>
                        <meta name="description" content="Descricao unica da pagina de oferta com tamanho adequado." />
                        <link rel="canonical" href="https://cliente.example/" />
                        <script type="application/ld+json">{"@type":"Organization","name":"Clinica"}</script>
                      </head>
                      <body>
                        <h1>Oferta principal</h1>
                        <p>Texto visivel da pagina de oferta com mais de trezentos caracteres para cumprir o minimo configurado da regra de conteudo. O paragrafo segue com detalhes da oferta, publico e chamada para contato da clinica, sem repetir o title e sem deixar a pagina rasa demais para a auditoria deterministica de SEO.</p>
                      </body>
                    </html>
                    """,
                    true),
            ],
            "User-agent: *\nDisallow:",
            "<urlset><url><loc>https://cliente.example/</loc></url></urlset>",
            [],
            1,
            false);
}
