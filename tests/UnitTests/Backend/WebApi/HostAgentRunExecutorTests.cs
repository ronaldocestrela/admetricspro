using Agents.Application.Abstractions;
using Agents.Application.Runs;
using Agents.Application.Strategy;
using Agents.Domain;
using Agents.Domain.Dossiers;
using Agents.Domain.Runs;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using NSubstitute;
using UnitTests.Backend.Agents.Application;
using SiteIntelligence.Application.Reports.Commands.BuildGeoReport;
using SiteIntelligence.Application.Reports.Commands.BuildSeoReport;
using SiteIntelligence.Application.Reports.Commands.DiscardSiteReport;
using SiteIntelligence.Application.Reports.Commands.GenerateSiteReportPdf;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Ideation;
using SocialPublishing.Application.Ideation.Commands.DiscardSocialIdeationPack;
using SocialPublishing.Application.Ideation.Commands.ExecuteSocialIdeation;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Posts;
using Tenants.Application.Workspaces.DTOs;
using Tenants.Application.Workspaces.Queries.GetWorkspaceById;
using WebApi.AgentsRuns;
using WebApi.Social;

namespace UnitTests.Backend.HostAgents;

/// <summary>
/// Testes do executor do host: Seo e Geo montam o relatório determinístico (Subfase 4.2).
/// </summary>
public sealed class HostAgentRunExecutorTests
{
    private readonly ICommandBus _bus = Substitute.For<ICommandBus>();
    private readonly IClientDossierRepository _dossiers = Substitute.For<IClientDossierRepository>();
    private readonly FakeAgentRunExecutor _fallback = new();
    private readonly IStrategyInputAssembler _assembler = Substitute.For<IStrategyInputAssembler>();
    private readonly IDigitalStrategistAgent _strategist = Substitute.For<IDigitalStrategistAgent>();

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
    /// Strategist não usa o agente falso: monta o pacote, chama o modelo e devolve o JSON do contrato.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_QuandoStrategist_NaoDeveDelegarAoFake()
    {
        var run = Running(AgentKind.Strategist);
        SeedDossier(run.WorkspaceId);
        SeedPackage(run.WorkspaceId);
        _strategist.GenerateAsync(Arg.Any<StrategyInputPackage>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Result<DigitalStrategistDraft>.Success(new DigitalStrategistDraft(DigitalStrategyDocumentTests.ValidJson(), 1800)));
        var executor = CreateExecutor();

        var outcome = await executor.ExecuteAsync(run, CancellationToken.None);

        outcome.Payload.IsSuccess.Should().BeTrue();
        outcome.Payload.Value.Should().Contain("agents.strategy.v1");
        outcome.Payload.Value.Should().NotBe(FakeAgentRunExecutor.MinimumPayloadJson);
        outcome.ProviderCalled.Should().BeTrue();
        outcome.Usage.LanguageTokens.Should().Be(1800);
        await _strategist.Received(1).GenerateAsync(Arg.Any<StrategyInputPackage>(), null, Arg.Any<CancellationToken>());
        await _bus.DidNotReceive().SendAsync(Arg.Any<BuildSeoReportCommand>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Strategist sem dossiê devolve Agents.DossierNotFound e não chama o modelo.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_QuandoStrategistSemDossie_DeveRetornarDossierNotFound()
    {
        var run = Running(AgentKind.Strategist);
        _assembler.AssembleAsync(run.WorkspaceId, Arg.Any<CancellationToken>())
            .Returns(Result<StrategyInputPackage>.Failure(AgentsErrors.DossierNotFound));
        var executor = CreateExecutor();

        var outcome = await executor.ExecuteAsync(run, CancellationToken.None);

        outcome.Payload.IsFailure.Should().BeTrue();
        outcome.Payload.Error.Code.Should().Be(AgentsErrors.DossierNotFound.Code);
        outcome.ProviderCalled.Should().BeFalse();
        await _strategist.DidNotReceive().GenerateAsync(Arg.Any<StrategyInputPackage>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Gate ok na primeira resposta não pede correção.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_QuandoStrategistGateOk_NaoDeveCorrigir()
    {
        var run = Running(AgentKind.Strategist);
        SeedPackage(run.WorkspaceId);
        _strategist.GenerateAsync(Arg.Any<StrategyInputPackage>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Result<DigitalStrategistDraft>.Success(new DigitalStrategistDraft(DigitalStrategyDocumentTests.ValidJson(), 900)));
        var executor = CreateExecutor();

        var outcome = await executor.ExecuteAsync(run, CancellationToken.None);

        outcome.Payload.IsSuccess.Should().BeTrue();
        await _strategist.Received(1).GenerateAsync(Arg.Any<StrategyInputPackage>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Primeira falha de gate pede uma correção; a segunda resposta válida segue.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_QuandoStrategistPrimeiraFalha_DeveCorrigirUmaVez()
    {
        var run = Running(AgentKind.Strategist);
        SeedPackage(run.WorkspaceId);
        var invalid = DigitalStrategyDocumentTests.ValidJson().Replace("\"paidSharePercent\": 100", "\"paidSharePercent\": 40");
        _strategist.GenerateAsync(Arg.Any<StrategyInputPackage>(), null, Arg.Any<CancellationToken>())
            .Returns(Result<DigitalStrategistDraft>.Success(new DigitalStrategistDraft(invalid, 700)));
        _strategist.GenerateAsync(Arg.Any<StrategyInputPackage>(), Arg.Is<string?>(hint => hint != null), Arg.Any<CancellationToken>())
            .Returns(Result<DigitalStrategistDraft>.Success(new DigitalStrategistDraft(DigitalStrategyDocumentTests.ValidJson(), 800)));
        var executor = CreateExecutor();

        var outcome = await executor.ExecuteAsync(run, CancellationToken.None);

        outcome.Payload.IsSuccess.Should().BeTrue();
        outcome.Usage.LanguageTokens.Should().Be(1500);
        await _strategist.Received(2).GenerateAsync(Arg.Any<StrategyInputPackage>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Segunda falha de gate devolve Agents.ProposalInvalid e não deixa proposta vigente.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_QuandoStrategistDuasFalhas_DeveRetornarProposalInvalid()
    {
        var run = Running(AgentKind.Strategist);
        SeedPackage(run.WorkspaceId);
        var invalid = DigitalStrategyDocumentTests.ValidJson().Replace("\"paidSharePercent\": 100", "\"paidSharePercent\": 40");
        _strategist.GenerateAsync(Arg.Any<StrategyInputPackage>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Result<DigitalStrategistDraft>.Success(new DigitalStrategistDraft(invalid, 500)));
        var executor = CreateExecutor();

        var outcome = await executor.ExecuteAsync(run, CancellationToken.None);

        outcome.Payload.IsFailure.Should().BeTrue();
        outcome.Payload.Error.Code.Should().Be(AgentsErrors.ProposalInvalid.Code);
        outcome.ProviderCalled.Should().BeTrue();
        await _strategist.Received(2).GenerateAsync(Arg.Any<StrategyInputPackage>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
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

    /// <summary>
    /// Corrida SocialIdeation relê o pedido, monta o dossiê e devolve o JSON fino com packId.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_QuandoSocialIdeation_DeveDevolverPackId()
    {
        var generation = SeedIdeationGeneration();
        var run = RunningSocialIdeation(generation);
        var packId = Guid.NewGuid();
        var assembler = Substitute.For<ISocialIdeationInputAssembler>();
        var generations = Substitute.For<IContentIdeaPackGenerationRepository>();
        generations.GetByIdAsync(generation.Id, Arg.Any<CancellationToken>()).Returns(generation);
        assembler.AssembleAsync(generation, Arg.Any<CancellationToken>())
            .Returns(Result<SocialIdeationDossier>.Success(SampleIdeationDossier(generation)));
        _bus.SendAsync(Arg.Any<ExecuteSocialIdeationCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result<SocialIdeationRunResult>.Success(new SocialIdeationRunResult(packId, 90)));
        var executor = new HostAgentRunExecutor(
            _bus,
            _fallback,
            _dossiers,
            _assembler,
            _strategist,
            assembler,
            generations);

        var outcome = await executor.ExecuteAsync(run, CancellationToken.None);

        outcome.Payload.IsSuccess.Should().BeTrue();
        outcome.Payload.Value.Should().Contain("social.idea-pack.v1");
        outcome.Payload.Value.Should().Contain(packId.ToString("D"));
        outcome.ProviderCalled.Should().BeTrue();
        outcome.Usage.LanguageTokens.Should().Be(90);
        await _bus.Received(1).SendAsync(
            Arg.Is<ExecuteSocialIdeationCommand>(command =>
                command.WorkspaceId == run.WorkspaceId
                && command.RunId == run.Id
                && command.GenerationId == generation.Id),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Corrida ImageGeneration despacha o comando social e devolve o JSON fino com postId.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_QuandoImageGeneration_DeveDespacharComandoSocial()
    {
        var workspaceId = Guid.NewGuid();
        var post = OrganicPost.CreateEditorialDraft(
            workspaceId,
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.StoryImage,
            ContentPillar.Authority,
            "Story",
            new DateTime(2026, 11, 2, 10, 0, 0),
            "America/Sao_Paulo",
            Guid.NewGuid()).Value;
        post.AcceptMaterializedIdea().IsSuccess.Should().BeTrue();
        post.ReplaceGeneratedImage("story.png", "image/png", 1080, 1920).IsSuccess.Should().BeTrue();

        var posts = Substitute.For<IOrganicPostRepository>();
        posts.GetByIdAsync(post.Id, Arg.Any<CancellationToken>()).Returns(post);
        _bus.SendAsync(Arg.Any<global::SocialPublishing.Application.Posts.Commands.ExecutePostImageGeneration.ExecutePostImageGenerationCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result<global::SocialPublishing.Application.Posts.DTOs.OrganicPostDto>.Success(
                global::SocialPublishing.Application.Posts.OrganicPostMapping.ToDto(post)));

        var run = AgentRun.Queue(
            workspaceId,
            AgentKind.ImageGeneration,
            $"{workspaceId:D}:ImageGeneration:{post.Id:N}",
            Guid.NewGuid()).Value;
        run.MarkRunning().IsSuccess.Should().BeTrue();

        var executor = new HostAgentRunExecutor(
            _bus,
            _fallback,
            _dossiers,
            posts: posts);
        var outcome = await executor.ExecuteAsync(run, CancellationToken.None);

        outcome.Payload.IsSuccess.Should().BeTrue();
        outcome.Payload.Value.Should().Contain(post.Id.ToString("D"));
        outcome.Usage.Images.Should().Be(1);
        await _bus.Received(1).SendAsync(
            Arg.Is<global::SocialPublishing.Application.Posts.Commands.ExecutePostImageGeneration.ExecutePostImageGenerationCommand>(
                command => command.PostId == post.Id),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Corrida VideoGeneration despacha o comando social e liquida a duração real.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_QuandoVideoGeneration_DeveDespacharComandoSocial()
    {
        var workspaceId = Guid.NewGuid();
        var post = OrganicPost.CreateEditorialDraft(
            workspaceId,
            Guid.NewGuid(),
            OrganicPlatform.Instagram,
            OrganicPostFormat.Reel,
            ContentPillar.Authority,
            "Reel",
            new DateTime(2026, 11, 2, 10, 0, 0),
            "America/Sao_Paulo",
            Guid.NewGuid()).Value;
        post.AcceptMaterializedIdea().IsSuccess.Should().BeTrue();
        post.ReplaceGeneratedVideo("reel.mp4", OrganicMediaMimeTypes.Mp4, 1080, 1920, 12_100).IsSuccess.Should().BeTrue();

        var posts = Substitute.For<IOrganicPostRepository>();
        posts.GetByIdAsync(post.Id, Arg.Any<CancellationToken>()).Returns(post);
        _bus.SendAsync(Arg.Any<global::SocialPublishing.Application.Posts.Commands.ExecutePostVideoGeneration.ExecutePostVideoGenerationCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result<global::SocialPublishing.Application.Posts.DTOs.OrganicPostDto>.Success(
                global::SocialPublishing.Application.Posts.OrganicPostMapping.ToDto(post)));

        var run = AgentRun.Queue(
            workspaceId,
            AgentKind.VideoGeneration,
            $"{workspaceId:D}:VideoGeneration:{post.Id:N}",
            Guid.NewGuid()).Value;
        run.MarkRunning().IsSuccess.Should().BeTrue();

        var executor = new HostAgentRunExecutor(
            _bus,
            _fallback,
            _dossiers,
            posts: posts);
        var outcome = await executor.ExecuteAsync(run, CancellationToken.None);

        outcome.Payload.IsSuccess.Should().BeTrue();
        outcome.Payload.Value.Should().Contain(post.Id.ToString("D"));
        outcome.Payload.Value.Should().Contain(HostAgentRunExecutor.PostVideoSchema);
        outcome.Usage.VideoSeconds.Should().Be(13);
        await _bus.Received(1).SendAsync(
            Arg.Is<global::SocialPublishing.Application.Posts.Commands.ExecutePostVideoGeneration.ExecutePostVideoGenerationCommand>(
                command => command.PostId == post.Id),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Compensate de SocialIdeation descarta o pacote órfão.
    /// </summary>
    [Fact]
    public async Task CompensateAsync_QuandoSocialIdeation_DeveDescartarPacote()
    {
        var generation = SeedIdeationGeneration();
        var run = RunningSocialIdeation(generation);
        var assembler = Substitute.For<ISocialIdeationInputAssembler>();
        var generations = Substitute.For<IContentIdeaPackGenerationRepository>();
        var executor = new HostAgentRunExecutor(
            _bus,
            _fallback,
            _dossiers,
            _assembler,
            _strategist,
            assembler,
            generations);

        await executor.CompensateAsync(run, CancellationToken.None);

        await _bus.Received(1).SendAsync(
            Arg.Is<DiscardSocialIdeationPackCommand>(command => command.RunId == run.Id),
            Arg.Any<CancellationToken>());
    }

    private HostAgentRunExecutor CreateExecutor() => new(_bus, _fallback, _dossiers, _assembler, _strategist);

    private static ContentIdeaPackGeneration SeedIdeationGeneration()
    {
        var generation = ContentIdeaPackGeneration.Create(
            Guid.NewGuid(),
            new DateOnly(2026, 11, 2),
            new DateOnly(2026, 11, 6),
            "America/Sao_Paulo",
            5,
            Guid.NewGuid()).Value;
        return generation;
    }

    private static AgentRun RunningSocialIdeation(ContentIdeaPackGeneration generation)
    {
        var run = AgentRun.Queue(
            generation.WorkspaceId,
            AgentKind.SocialIdeation,
            $"{generation.WorkspaceId:D}:SocialIdeation:{generation.Id:N}",
            Guid.NewGuid()).Value;
        run.MarkRunning().IsSuccess.Should().BeTrue();
        return run;
    }

    private static SocialIdeationDossier SampleIdeationDossier(ContentIdeaPackGeneration generation)
    {
        var brand = BrandVoiceProfile.Create(
            generation.WorkspaceId,
            "Tom",
            "Persona",
            ["https://example.com"],
            [],
            EmojiPolicy.Allowed,
            20,
            40,
            20,
            25,
            15).Value;
        return new SocialIdeationDossier(
            generation.WorkspaceId,
            brand,
            [],
            generation.RangeStart,
            generation.RangeEnd,
            generation.TimeZoneId,
            generation.PostsPerWeek,
            [OrganicPlatform.Instagram],
            generation.StrategyProposalId,
            StrategyCitationKeys.FromPlanCounts(1, 0, 0),
            "Oferta",
            "ICP",
            "Posicionamento",
            ["Acao"],
            [],
            [],
            "Atrair",
            "Capturar",
            "Converter",
            []);
    }

    private void SeedPackage(Guid workspaceId)
    {
        var package = new StrategyInputPackage(
            new StrategyDossierSlice(
                Guid.NewGuid(),
                workspaceId,
                1,
                "https://cliente.example/oferta",
                "Consultoria de tráfego pago",
                "Agências de médio porte no Brasil",
                5000m,
                [AcquisitionChannel.OrganicInstagram, AcquisitionChannel.MetaAds],
                "Brasil",
                "São Paulo",
                ["garantido"],
                [],
                []),
            BrandVoice: null,
            Seo: null,
            Geo: null,
            new StrategyConnectionsSlice(true, true, ["MetaAds"]),
            DateTime.UtcNow.AddDays(-28),
            DateTime.UtcNow,
            new StrategyPaidMetricsSlice([], null, null, null, null),
            SocialMetrics: null,
            ["brandVoice", "seoReport", "geoReport", "socialMetrics"]);
        _assembler.AssembleAsync(workspaceId, Arg.Any<CancellationToken>())
            .Returns(Result<StrategyInputPackage>.Success(package));
    }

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
