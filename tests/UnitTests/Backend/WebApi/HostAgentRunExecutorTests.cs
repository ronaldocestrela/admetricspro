using Agents.Application.Abstractions;
using Agents.Application.Runs;
using Agents.Domain;
using Agents.Domain.Dossiers;
using Agents.Domain.Runs;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using NSubstitute;
using SiteIntelligence.Application.Reports.Commands.BuildGeoReport;
using SiteIntelligence.Application.Reports.Commands.BuildSeoReport;
using SiteIntelligence.Application.Reports.Commands.DiscardSiteReport;
using SiteIntelligence.Application.Reports.Commands.GenerateSiteReportPdf;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;
using Tenants.Application.Workspaces.DTOs;
using Tenants.Application.Workspaces.Queries.GetWorkspaceById;
using WebApi.AgentsRuns;

namespace UnitTests.Backend.HostAgents;

/// <summary>
/// Testes do executor do host: Seo e Geo montam o relatório determinístico (Subfase 4.2).
/// </summary>
public sealed class HostAgentRunExecutorTests
{
    private readonly ICommandBus _bus = Substitute.For<ICommandBus>();
    private readonly IClientDossierRepository _dossiers = Substitute.For<IClientDossierRepository>();
    private readonly FakeAgentRunExecutor _fallback = new();

    /// <summary>
    /// Corrida Seo lê o dossiê, envia BuildSeoReportCommand e liquida um crawl, sem tokens.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_QuandoSeo_DeveMontarRelatorioEDevolverReportId()
    {
        var run = Running(AgentKind.Seo);
        SeedDossier(run.WorkspaceId);
        SeedWorkspace(run.WorkspaceId, "Clinica");
        var report = CrawledReport(run.WorkspaceId, run.Id);
        _bus.SendAsync(Arg.Any<BuildSeoReportCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result<SiteReport>.Success(report));
        _bus.SendAsync(Arg.Any<GenerateSiteReportPdfCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        var executor = CreateExecutor();

        var outcome = await executor.ExecuteAsync(run, CancellationToken.None);

        outcome.Payload.IsSuccess.Should().BeTrue();
        outcome.Payload.Value.Should().Contain(report.Id.ToString("D"));
        outcome.Payload.Value.Should().Contain("\"schema\":\"siteintel.report.v1\"");
        outcome.Payload.Value.Should().Contain("\"kind\":\"Seo\"");
        outcome.ProviderCalled.Should().BeTrue();
        outcome.Usage.LanguageTokens.Should().Be(0);
        outcome.Usage.SiteCrawls.Should().Be(1);
        await _bus.Received(1).SendAsync(
            Arg.Is<BuildSeoReportCommand>(command =>
                command.WorkspaceId == run.WorkspaceId
                && command.RunId == run.Id
                && command.SeedUrl == "https://cliente.example/oferta"
                && command.WorkspaceName == "Clinica"
                && command.Offer == "Consulta inicial"
                && command.MarketCountry == "BR"
                && command.MarketCity == "Sao Paulo"),
            Arg.Any<CancellationToken>());
        await _bus.Received(1).SendAsync(
            Arg.Is<GenerateSiteReportPdfCommand>(command =>
                command.ReportId == report.Id && command.WorkspaceId == run.WorkspaceId),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Falha ao gerar o PDF não falha a corrida Seo nem altera o JSON da proposta.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_QuandoPdfFalha_DeveManterSucessoDoRelatorio()
    {
        var run = Running(AgentKind.Seo);
        SeedDossier(run.WorkspaceId);
        SeedWorkspace(run.WorkspaceId, "Clinica");
        var report = CrawledReport(run.WorkspaceId, run.Id);
        _bus.SendAsync(Arg.Any<BuildSeoReportCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result<SiteReport>.Success(report));
        _bus.SendAsync(Arg.Any<GenerateSiteReportPdfCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure(BuildingBlocks.Application.Storage.StorageErrors.WriteFailed));
        var executor = CreateExecutor();

        var outcome = await executor.ExecuteAsync(run, CancellationToken.None);

        outcome.Payload.IsSuccess.Should().BeTrue();
        outcome.Payload.Value.Should().Contain(report.Id.ToString("D"));
        outcome.Payload.Value.Should().Contain("\"schema\":\"siteintel.report.v1\"");
    }

    /// <summary>
    /// Workspace sem dossiê devolve Agents.DossierNotFound e não chama o comando de relatório.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_QuandoSeoSemDossie_DeveRetornarDossierNotFound()
    {
        var run = Running(AgentKind.Seo);
        _dossiers.GetCurrentByWorkspaceAsync(run.WorkspaceId, Arg.Any<CancellationToken>())
            .Returns((ClientDossier?)null);
        var executor = CreateExecutor();

        var outcome = await executor.ExecuteAsync(run, CancellationToken.None);

        outcome.Payload.IsFailure.Should().BeTrue();
        outcome.Payload.Error.Code.Should().Be(AgentsErrors.DossierNotFound.Code);
        outcome.ProviderCalled.Should().BeFalse();
        outcome.Usage.SiteCrawls.Should().Be(0);
        await _bus.DidNotReceive().SendAsync(Arg.Any<BuildSeoReportCommand>(), Arg.Any<CancellationToken>());
        await _bus.DidNotReceive().SendAsync(Arg.Any<BuildGeoReportCommand>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Corrida Geo lê o dossiê, envia BuildGeoReportCommand, tenta o PDF e liquida o crawl.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_QuandoGeo_DeveMontarRelatorioEDevolverReportId()
    {
        var run = Running(AgentKind.Geo);
        SeedDossier(run.WorkspaceId);
        SeedWorkspace(run.WorkspaceId, "Clinica");
        var report = CrawledGeoReport(run.WorkspaceId, run.Id);
        _bus.SendAsync(Arg.Any<BuildGeoReportCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result<BuildGeoReportResult>.Success(new BuildGeoReportResult(report, CrawlPerformed: true)));
        _bus.SendAsync(Arg.Any<GenerateSiteReportPdfCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        var executor = CreateExecutor();

        var outcome = await executor.ExecuteAsync(run, CancellationToken.None);

        outcome.Payload.IsSuccess.Should().BeTrue();
        outcome.Payload.Value.Should().Contain(report.Id.ToString("D"));
        outcome.Payload.Value.Should().Contain("\"kind\":\"Geo\"");
        outcome.ProviderCalled.Should().BeTrue();
        outcome.Usage.SiteCrawls.Should().Be(1);
        await _bus.Received(1).SendAsync(
            Arg.Is<BuildGeoReportCommand>(command =>
                command.WorkspaceId == run.WorkspaceId
                && command.RunId == run.Id
                && command.SeedUrl == "https://cliente.example/oferta"
                && command.Offer == "Consulta inicial"),
            Arg.Any<CancellationToken>());
        await _bus.Received(1).SendAsync(Arg.Any<GenerateSiteReportPdfCommand>(), Arg.Any<CancellationToken>());
        await _bus.DidNotReceive().SendAsync(Arg.Any<BuildSeoReportCommand>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Reuso de snapshot liquida SiteCrawls zero.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_QuandoGeoReusaSnapshot_NaoDeveLiquidarCrawl()
    {
        var run = Running(AgentKind.Geo);
        SeedDossier(run.WorkspaceId);
        SeedWorkspace(run.WorkspaceId, "Clinica");
        var report = CrawledGeoReport(run.WorkspaceId, run.Id);
        _bus.SendAsync(Arg.Any<BuildGeoReportCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result<BuildGeoReportResult>.Success(new BuildGeoReportResult(report, CrawlPerformed: false)));
        _bus.SendAsync(Arg.Any<GenerateSiteReportPdfCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        var executor = CreateExecutor();

        var outcome = await executor.ExecuteAsync(run, CancellationToken.None);

        outcome.Payload.IsSuccess.Should().BeTrue();
        outcome.Usage.SiteCrawls.Should().Be(0);
        outcome.ProviderCalled.Should().BeTrue();
    }

    /// <summary>
    /// Workspace sem dossiê na corrida Geo devolve Agents.DossierNotFound.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_QuandoGeoSemDossie_DeveRetornarDossierNotFound()
    {
        var run = Running(AgentKind.Geo);
        _dossiers.GetCurrentByWorkspaceAsync(run.WorkspaceId, Arg.Any<CancellationToken>())
            .Returns((ClientDossier?)null);
        var executor = CreateExecutor();

        var outcome = await executor.ExecuteAsync(run, CancellationToken.None);

        outcome.Payload.IsFailure.Should().BeTrue();
        outcome.Payload.Error.Code.Should().Be(AgentsErrors.DossierNotFound.Code);
        outcome.ProviderCalled.Should().BeFalse();
        await _bus.DidNotReceive().SendAsync(Arg.Any<BuildGeoReportCommand>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Strategist continua no agente falso e não chama SiteIntelligence.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_QuandoStrategist_DeveDelegarAoFake()
    {
        var run = Running(AgentKind.Strategist);
        var executor = CreateExecutor();

        var outcome = await executor.ExecuteAsync(run, CancellationToken.None);

        outcome.Payload.IsSuccess.Should().BeTrue();
        outcome.Payload.Value.Should().Be(FakeAgentRunExecutor.MinimumPayloadJson);
        await _bus.DidNotReceive().SendAsync(Arg.Any<BuildSeoReportCommand>(), Arg.Any<CancellationToken>());
        await _bus.DidNotReceive().SendAsync(Arg.Any<BuildGeoReportCommand>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Falha do comando de relatório vira falha do executor com o código Site.*.
    /// Crawl tentado liquida a unidade de SiteCrawl.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_QuandoRelatorioFalha_DevePropagarCodigoSite()
    {
        var run = Running(AgentKind.Seo);
        SeedDossier(run.WorkspaceId);
        SeedWorkspace(run.WorkspaceId, "Clinica");
        _bus.SendAsync(Arg.Any<BuildSeoReportCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result<SiteReport>.Failure(SiteIntelligenceErrors.UrlUnreachable));
        var executor = CreateExecutor();

        var outcome = await executor.ExecuteAsync(run, CancellationToken.None);

        outcome.Payload.IsFailure.Should().BeTrue();
        outcome.Payload.Error.Code.Should().Be(SiteIntelligenceErrors.UrlUnreachable.Code);
        outcome.ProviderCalled.Should().BeTrue();
        outcome.Usage.SiteCrawls.Should().Be(1);
        outcome.Usage.LanguageTokens.Should().Be(0);
        await _bus.DidNotReceive().SendAsync(Arg.Any<GenerateSiteReportPdfCommand>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Tokens liquidados vêm do relatório quando a síntese rodou.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_QuandoSinteseConsomeTokens_DeveLiquidarUsoDoRelatorio()
    {
        var run = Running(AgentKind.Seo);
        SeedDossier(run.WorkspaceId);
        SeedWorkspace(run.WorkspaceId, "Clinica");
        var report = CrawledReport(run.WorkspaceId, run.Id);
        report.ApplySynthesis("Sumário da auditoria.", [], languageTokens: 1200).IsSuccess.Should().BeTrue();
        _bus.SendAsync(Arg.Any<BuildSeoReportCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result<SiteReport>.Success(report));
        _bus.SendAsync(Arg.Any<GenerateSiteReportPdfCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        var executor = CreateExecutor();

        var outcome = await executor.ExecuteAsync(run, CancellationToken.None);

        outcome.Payload.IsSuccess.Should().BeTrue();
        outcome.Usage.LanguageTokens.Should().Be(1200);
        outcome.Usage.SiteCrawls.Should().Be(1);
        await _bus.Received(1).SendAsync(Arg.Any<GenerateSiteReportPdfCommand>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Falha de contrato antes do crawl não marca o provedor como chamado.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_QuandoWorkspaceRequired_NaoDeveMarcarCrawl()
    {
        var run = Running(AgentKind.Seo);
        SeedDossier(run.WorkspaceId);
        SeedWorkspace(run.WorkspaceId, "Clinica");
        _bus.SendAsync(Arg.Any<BuildSeoReportCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result<SiteReport>.Failure(SiteIntelligenceErrors.WorkspaceRequired));
        var executor = CreateExecutor();

        var outcome = await executor.ExecuteAsync(run, CancellationToken.None);

        outcome.Payload.IsFailure.Should().BeTrue();
        outcome.Payload.Error.Code.Should().Be(SiteIntelligenceErrors.WorkspaceRequired.Code);
        outcome.ProviderCalled.Should().BeFalse();
        outcome.Usage.SiteCrawls.Should().Be(0);
    }

    /// <summary>
    /// Compensate de Seo descarta o relatório da corrida.
    /// </summary>
    [Fact]
    public async Task CompensateAsync_QuandoSeo_DeveDescartarRelatorio()
    {
        var run = Running(AgentKind.Seo);
        _bus.SendAsync(Arg.Any<DiscardSiteReportCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        var executor = CreateExecutor();

        await executor.CompensateAsync(run, CancellationToken.None);

        await _bus.Received(1).SendAsync(
            Arg.Is<DiscardSiteReportCommand>(command => command.RunId == run.Id),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Compensate de Geo descarta o relatório da corrida.
    /// </summary>
    [Fact]
    public async Task CompensateAsync_QuandoGeo_DeveDescartarRelatorio()
    {
        var run = Running(AgentKind.Geo);
        _bus.SendAsync(Arg.Any<DiscardSiteReportCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        var executor = CreateExecutor();

        await executor.CompensateAsync(run, CancellationToken.None);

        await _bus.Received(1).SendAsync(
            Arg.Is<DiscardSiteReportCommand>(command => command.RunId == run.Id),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Compensate de Strategist não chama SiteIntelligence.
    /// </summary>
    [Fact]
    public async Task CompensateAsync_QuandoStrategist_NaoDeveDescartar()
    {
        var run = Running(AgentKind.Strategist);
        var executor = CreateExecutor();

        await executor.CompensateAsync(run, CancellationToken.None);

        await _bus.DidNotReceive().SendAsync(Arg.Any<DiscardSiteReportCommand>(), Arg.Any<CancellationToken>());
    }

    private HostAgentRunExecutor CreateExecutor() => new(_bus, _fallback, _dossiers);

    private void SeedDossier(Guid workspaceId)
    {
        var dossier = ClientDossier.Create(
            workspaceId,
            "https://cliente.example/oferta",
            "Consulta inicial",
            "Adultos 30-50",
            1500m,
            [AcquisitionChannel.MetaAds],
            "BR",
            "Sao Paulo",
            null,
            null,
            null).Value;
        _dossiers.GetCurrentByWorkspaceAsync(workspaceId, Arg.Any<CancellationToken>())
            .Returns(dossier);
    }

    private void SeedWorkspace(Guid workspaceId, string name)
    {
        _bus.QueryAsync(Arg.Any<GetWorkspaceByIdQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result<WorkspaceDto>.Success(new WorkspaceDto(
                workspaceId,
                name,
                "00000000000",
                0,
                null,
                true,
                DateTime.UtcNow,
                null)));
    }

    private static SiteReport CrawledReport(Guid workspaceId, Guid runId) =>
        SiteReport.Create(
            workspaceId,
            SiteReportKind.Seo,
            runId,
            pagesCrawled: 1,
            crawlRan: true,
            findings: []).Value;

    private static SiteReport CrawledGeoReport(Guid workspaceId, Guid runId) =>
        SiteReport.Create(
            workspaceId,
            SiteReportKind.Geo,
            runId,
            pagesCrawled: 1,
            crawlRan: true,
            findings: []).Value;

    private static AgentRun Running(AgentKind kind)
    {
        var run = AgentRun.Queue(Guid.NewGuid(), kind, "host-key", Guid.NewGuid()).Value;
        run.MarkRunning().IsSuccess.Should().BeTrue();
        return run;
    }
}
