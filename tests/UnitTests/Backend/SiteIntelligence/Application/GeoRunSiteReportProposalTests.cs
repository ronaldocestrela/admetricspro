using Agents.Application.Abstractions;
using Agents.Application.Proposals;
using Agents.Application.Runs;
using Agents.Application.Runs.Commands.ExecuteAgentRun;
using Agents.Domain;
using Agents.Domain.Dossiers;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;
using Agents.Domain.Usage;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Domain.Primitives;
using BuildingBlocks.Domain.Tenants;
using BuildingBlocks.Infrastructure.MultiTenancy;
using FluentAssertions;
using NSubstitute;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Application.Geo;
using SiteIntelligence.Application.Reports;
using SiteIntelligence.Application.Reports.Commands.BuildGeoReport;
using SiteIntelligence.Application.Reports.Commands.DiscardSiteReport;
using SiteIntelligence.Application.Reports.Commands.GenerateSiteReportPdf;
using SiteIntelligence.Application.Reports.Commands.RecordSiteReport;
using SiteIntelligence.Application.Seo;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;
using SiteIntelligence.Infrastructure.Seo;
using Tenants.Application.Workspaces.DTOs;
using Tenants.Application.Workspaces.Queries.GetWorkspaceById;
using WebApi.AgentsRuns;

namespace UnitTests.Backend.SiteIntelligence.Application;

/// <summary>
/// Caso de uso coordenado: corrida Geo crawleia, grava relatório com achados e proposta com o mesmo reportId (Subfase 4.2).
/// </summary>
public sealed class GeoRunSiteReportProposalTests
{
    /// <summary>
    /// Completar uma corrida Geo deixa SiteReport com achados e AgentProposal cujo JSON cita o reportId.
    /// </summary>
    [Fact]
    public async Task Execute_QuandoGeo_DeveGravarRelatorioComAchadosEPropostaComReportId()
    {
        var harness = Harness.Create();
        var run = harness.SeedQueuedGeo();

        var result = await harness.Execute.Handle(new ExecuteAgentRunCommand(run.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        run.Status.Should().Be(AgentRunStatus.Succeeded);
        harness.Reports.Items.Should().ContainSingle();
        var report = harness.Reports.Items[0];
        report.RunId.Should().Be(run.Id);
        report.WorkspaceId.Should().Be(run.WorkspaceId);
        report.Kind.Should().Be(SiteReportKind.Geo);
        report.Status.Should().Be(SiteReportStatus.Recorded);
        report.CrawlRan.Should().BeTrue();
        report.PagesCrawled.Should().BeGreaterThanOrEqualTo(1);
        report.Findings.Should().Contain(finding => finding.Code == GeoFindingCodes.LlmsTxtMissing);
        report.SpeedStatus.Should().Be(SiteSpeedStatus.NotMeasured);
        harness.Proposals.Items.Should().ContainSingle();
        var proposal = harness.Proposals.Items[0];
        proposal.Status.Should().Be(ProposalStatus.PendingApproval);
        proposal.PayloadJson.Should().Contain(report.Id.ToString("D"));
        proposal.PayloadJson.Should().Contain("\"kind\":\"Geo\"");
        proposal.RunId.Should().Be(run.Id);
        harness.CrawlerCalls.Should().Be(1);
    }

    /// <summary>
    /// Gate que recusa o JSON falha a corrida, não grava proposta e descarta o relatório.
    /// </summary>
    [Fact]
    public async Task Execute_QuandoGateRecusa_DeveDescartarRelatorioSemProposta()
    {
        var harness = Harness.Create(gateAccepts: false);
        var run = harness.SeedQueuedGeo();

        var result = await harness.Execute.Handle(new ExecuteAgentRunCommand(run.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Agents.ProposalInvalid");
        run.Status.Should().Be(AgentRunStatus.Failed);
        harness.Proposals.Items.Should().BeEmpty();
        harness.Reports.Items.Should().ContainSingle();
        harness.Reports.Items[0].Status.Should().Be(SiteReportStatus.Discarded);
    }

    /// <summary>
    /// Falha ao gravar o PDF não impede a proposta PendingApproval nem o JSON do relatório.
    /// </summary>
    [Fact]
    public async Task Execute_QuandoPdfFalha_DeveManterPropostaPendente()
    {
        var harness = Harness.Create(pdfFails: true);
        var run = harness.SeedQueuedGeo();

        var result = await harness.Execute.Handle(new ExecuteAgentRunCommand(run.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        run.Status.Should().Be(AgentRunStatus.Succeeded);
        harness.Reports.Items.Should().ContainSingle();
        harness.Reports.Items[0].PdfObjectKey.Should().BeNull();
        harness.Proposals.Items.Should().ContainSingle();
        harness.Proposals.Items[0].Status.Should().Be(ProposalStatus.PendingApproval);
        harness.Proposals.Items[0].PayloadJson.Should().Contain(harness.Reports.Items[0].Id.ToString("D"));
    }

    /// <summary>
    /// Host sem dossiê falha a corrida com Agents.DossierNotFound e não crawleia.
    /// </summary>
    [Fact]
    public async Task Execute_QuandoSemDossie_DeveFalharSemRelatorio()
    {
        var harness = Harness.Create(seedDossier: false);
        var run = harness.SeedQueuedGeo();

        var result = await harness.Execute.Handle(new ExecuteAgentRunCommand(run.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.DossierNotFound.Code);
        run.Status.Should().Be(AgentRunStatus.Failed);
        harness.Reports.Items.Should().BeEmpty();
        harness.Proposals.Items.Should().BeEmpty();
        harness.CrawlerCalls.Should().Be(0);
    }

    /// <summary>
    /// Site.UrlUnreachable falha a corrida e não deixa proposta nem relatório.
    /// </summary>
    [Fact]
    public async Task Execute_QuandoUrlUnreachable_DeveFalharSemProposta()
    {
        var harness = Harness.Create(crawlUnreachable: true);
        var run = harness.SeedQueuedGeo();

        var result = await harness.Execute.Handle(new ExecuteAgentRunCommand(run.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.UrlUnreachable.Code);
        run.Status.Should().Be(AgentRunStatus.Failed);
        harness.Reports.Items.Should().BeEmpty();
        harness.Proposals.Items.Should().BeEmpty();
    }

    private sealed class Harness
    {
        public InMemorySiteReportRepository Reports { get; private init; } = null!;
        public InMemoryProposalBag Proposals { get; private init; } = null!;
        public ExecuteAgentRunCommandHandler Execute { get; private init; } = null!;
        public int CrawlerCalls => _crawlerCalls.Value;

        private StrongBox _crawlerCalls = null!;

        public static Harness Create(
            bool gateAccepts = true,
            bool seedDossier = true,
            bool crawlUnreachable = false,
            bool pdfFails = false)
        {
            var reports = new InMemorySiteReportRepository();
            var unitOfWork = Substitute.For<ISiteIntelligenceUnitOfWork>();
            unitOfWork.CommitAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(1));
            var store = new SiteReportStore(reports, unitOfWork);
            var record = new RecordSiteReportCommandHandler(store);
            var pdfStore = Substitute.For<BuildingBlocks.Application.Storage.IReportPdfStore>();
            pdfStore.DeleteAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(Result.Success());
            pdfStore.SaveAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<Stream>(), Arg.Any<CancellationToken>())
                .Returns(pdfFails
                    ? Result<string>.Failure(BuildingBlocks.Application.Storage.StorageErrors.WriteFailed)
                    : Result<string>.Success("tenant/workspace/report.pdf"));
            var generator = Substitute.For<ISiteReportPdfGenerator>();
            generator.GenerateAsync(Arg.Any<SiteReportPdfModel>(), Arg.Any<CancellationToken>())
                .Returns(Result<byte[]>.Success([0x25, 0x50, 0x44, 0x46]));
            var generatePdf = new GenerateSiteReportPdfCommandHandler(
                reports,
                unitOfWork,
                generator,
                pdfStore);
            var discard = new DiscardSiteReportCommandHandler(store, reports, pdfStore);

            var crawlerCalls = new StrongBox();
            var crawler = Substitute.For<ISiteCrawler>();
            crawler.CrawlAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>())
                .Returns(_ =>
                {
                    crawlerCalls.Value++;
                    return crawlUnreachable
                        ? Result<SiteCrawlSnapshot>.Failure(SiteIntelligenceErrors.UrlUnreachable)
                        : Result<SiteCrawlSnapshot>.Success(SnapshotWithoutLlmsTxt());
                });
            var evaluator = new GeoFindingEvaluator(new AngleSharpHtmlPageExtractor());
            var summarizer = Substitute.For<IGeoReportSummarizer>();
            summarizer.SummarizeAsync(Arg.Any<GeoReportSummaryRequest>(), Arg.Any<CancellationToken>())
                .Returns(Result<SeoReportSynthesisDraft>.Failure(SiteIntelligenceErrors.SummaryUnavailable));
            var build = new BuildGeoReportCommandHandler(
                crawler,
                evaluator,
                store,
                summarizer,
                new FakeSiteCrawlSnapshotStore());

            var dossiers = new InMemoryDossierBag();
            var bus = new DispatchingCommandBus(record, discard, build, generatePdf);
            var executor = new HostAgentRunExecutor(bus, new FakeAgentRunExecutor(), dossiers);

            var runs = new InMemoryRunBag();
            var proposals = new InMemoryProposalBag();
            var agentsUow = Substitute.For<IAgentsUnitOfWork>();
            agentsUow.CommitAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(1));
            IProposalGateRegistry gates = gateAccepts
                ? new ProposalGateRegistry(CreateHostGates(reports))
                : new ProposalGateRegistry(new Dictionary<AgentKind, IProposalGate>
                {
                    [AgentKind.Geo] = new RejectingGate(),
                });
            var tenants = Substitute.For<ITenantContextAccessor>();
            tenants.TenantContext.Returns(TenantContext.Create(
                Guid.Parse("11111111-1111-1111-1111-111111111111"),
                null,
                TenantResolutionSource.Header));

            var execute = new ExecuteAgentRunCommandHandler(
                runs,
                proposals,
                agentsUow,
                executor,
                gates,
                new EmptyLedger(),
                new AlwaysEnabledFeatures(),
                tenants);

            return new Harness
            {
                Reports = reports,
                Proposals = proposals,
                Execute = execute,
                Runs = runs,
                Dossiers = dossiers,
                SeedDossierOnCreate = seedDossier,
                _crawlerCalls = crawlerCalls,
            };
        }

        public InMemoryRunBag Runs { get; private init; } = null!;
        public InMemoryDossierBag Dossiers { get; private init; } = null!;
        public bool SeedDossierOnCreate { get; private init; }

        public AgentRun SeedQueuedGeo()
        {
            var run = AgentRun.Queue(Guid.NewGuid(), AgentKind.Geo, "coord-geo-key", Guid.NewGuid()).Value;
            Runs.Add(run);
            if (SeedDossierOnCreate)
            {
                Dossiers.Add(ClientDossier.Create(
                    run.WorkspaceId,
                    "https://cliente.example/",
                    "Consulta inicial",
                    "Adultos 30-50",
                    1500m,
                    [AcquisitionChannel.MetaAds],
                    "BR",
                    "Sao Paulo",
                    null,
                    null,
                    null).Value);
            }

            return run;
        }

        private static SiteCrawlSnapshot SnapshotWithoutLlmsTxt() =>
            new(
                "https://cliente.example/",
                [
                    new SiteCrawledPage(
                        "https://cliente.example/",
                        200,
                        "text/html",
                        """
                        <html>
                          <head>
                            <title>Clinica</title>
                            <meta name="description" content="Descricao unica da pagina de oferta com tamanho adequado." />
                            <link rel="canonical" href="https://cliente.example/" />
                            <script type="application/ld+json">{"@type":"Organization","name":"Clinica"}</script>
                          </head>
                          <body>
                            <h1>Oferta principal</h1>
                            <p>Texto visivel da pagina de oferta com mais de trezentos caracteres para cumprir o minimo configurado da regra de conteudo. O paragrafo segue com detalhes da oferta, publico e chamada para contato da clinica.</p>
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

    private sealed class StrongBox
    {
        public int Value { get; set; }
    }

    private sealed class DispatchingCommandBus(
        RecordSiteReportCommandHandler record,
        DiscardSiteReportCommandHandler discard,
        BuildGeoReportCommandHandler build,
        GenerateSiteReportPdfCommandHandler generatePdf) : ICommandBus
    {
        public Task<Result> SendAsync(ICommand command, CancellationToken cancellationToken = default) =>
            command switch
            {
                DiscardSiteReportCommand discardCommand => discard.Handle(discardCommand, cancellationToken),
                GenerateSiteReportPdfCommand pdfCommand =>
                    generatePdf.Handle(pdfCommand, cancellationToken),
                _ => Task.FromResult(Result.Failure(Error.Failure("Test.UnknownCommand", "Comando não mapeado."))),
            };

        public Task<Result<TResponse>> SendAsync<TResponse>(
            ICommand<TResponse> command,
            CancellationToken cancellationToken = default) =>
            command switch
            {
                RecordSiteReportCommand recordCommand => CastGuid<TResponse>(record.Handle(recordCommand, cancellationToken)),
                BuildGeoReportCommand buildCommand => CastResult<TResponse>(build.Handle(buildCommand, cancellationToken)),
                _ => Task.FromResult(Result<TResponse>.Failure(Error.Failure("Test.UnknownCommand", "Comando não mapeado."))),
            };

        public Task<Result<TResponse>> QueryAsync<TResponse>(
            IQuery<TResponse> query,
            CancellationToken cancellationToken = default) =>
            query switch
            {
                GetWorkspaceByIdQuery workspaceQuery => CastWorkspace<TResponse>(workspaceQuery),
                _ => Task.FromResult(Result<TResponse>.Failure(Error.Failure("Test.UnknownQuery", "Consulta não mapeada."))),
            };

        public Task<Result<TResponse>> SendAsync<TResponse>(
            IQuery<TResponse> query,
            CancellationToken cancellationToken = default) =>
            QueryAsync(query, cancellationToken);

        private static Task<Result<TResponse>> CastWorkspace<TResponse>(GetWorkspaceByIdQuery query)
        {
            var dto = new WorkspaceDto(
                query.Id,
                "Clinica",
                "00000000000",
                0,
                null,
                true,
                DateTime.UtcNow,
                null);
            return Task.FromResult(Result<TResponse>.Success((TResponse)(object)dto));
        }

        private static async Task<Result<TResponse>> CastGuid<TResponse>(Task<Result<Guid>> task)
        {
            var result = await task;
            if (result.IsFailure)
            {
                return Result<TResponse>.Failure(result.Error);
            }

            return Result<TResponse>.Success((TResponse)(object)result.Value);
        }

        private static async Task<Result<TResponse>> CastResult<TResponse>(Task<Result<BuildGeoReportResult>> task)
        {
            var result = await task;
            if (result.IsFailure)
            {
                return Result<TResponse>.Failure(result.Error);
            }

            return Result<TResponse>.Success((TResponse)(object)result.Value);
        }
    }

    private sealed class InMemoryDossierBag : IClientDossierRepository
    {
        private readonly List<ClientDossier> _items = [];

        public void Add(ClientDossier dossier) => _items.Add(dossier);

        public Task<ClientDossier?> GetCurrentByWorkspaceAsync(
            Guid workspaceId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.FirstOrDefault(item =>
                item.WorkspaceId == workspaceId && item.Status == DossierStatus.Current));

        public Task<IReadOnlyList<ClientDossier>> ListCurrentAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ClientDossier>>(
                _items.Where(item => item.Status == DossierStatus.Current).ToList());

        public Task AddAsync(ClientDossier dossier, CancellationToken cancellationToken = default)
        {
            _items.Add(dossier);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(ClientDossier dossier, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private static Dictionary<AgentKind, IProposalGate> CreateHostGates(InMemorySiteReportRepository reports)
    {
        var generic = new NonEmptyJsonProposalGate();
        var geo = new WebApi.AgentsRuns.GeoProposalGate(reports);
        return Enum.GetValues<AgentKind>().ToDictionary(
            kind => kind,
            kind => kind == AgentKind.Geo ? (IProposalGate)geo : generic);
    }

    private sealed class RejectingGate : IProposalGate
    {
        public Task<Result<ProposalDocument>> EvaluateAsync(
            string payloadJson,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<ProposalDocument>.Failure(AgentsErrors.ProposalInvalid));
    }

    private sealed class AlwaysEnabledFeatures : IAgentsFeaturePolicy
    {
        public Task<bool> IsRunEnabledAsync(Guid tenantId, AgentKind kind, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<bool> IsDispatchKilledAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<bool> IsPaidMutationsKilledAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<bool> IsAutoApplyEnabledAsync(Guid tenantId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
    }

    private sealed class EmptyLedger : IAgentUsageLedgerRepository
    {
        public Task<AgentUsageMonth> GetOrCreateMonthAsync(
            int year,
            int month,
            AgentUsageClass usageClass,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(AgentUsageMonth.Open(year, month, usageClass));

        public Task AddReservationAsync(
            AgentUsageReservation reservation,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<IReadOnlyList<AgentUsageReservation>> ListByRunIdAsync(
            Guid runId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AgentUsageReservation>>([]);

        public Task UpdateMonthAsync(
            AgentUsageMonth month,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task UpdateReservationAsync(
            AgentUsageReservation reservation,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class InMemoryRunBag : IAgentRunRepository
    {
        private readonly List<AgentRun> _items = [];

        public void Add(AgentRun run) => _items.Add(run);

        public Task<AgentRun?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.FirstOrDefault(run => run.Id == id));

        public Task<AgentRun?> GetLatestByIdempotencyKeyAsync(
            Guid workspaceId,
            AgentKind kind,
            string idempotencyKey,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<AgentRun?>(null);

        public Task AddAsync(AgentRun run, CancellationToken cancellationToken = default)
        {
            _items.Add(run);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(AgentRun run, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<int> CountByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.Count(run => run.WorkspaceId == workspaceId));

        public Task<IReadOnlyList<AgentRun>> ListByWorkspaceAsync(
            Guid workspaceId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AgentRun>>(_items.Where(run => run.WorkspaceId == workspaceId).ToList());
    }

    internal sealed class InMemoryProposalBag : IAgentProposalRepository
    {
        public List<AgentProposal> Items { get; } = [];

        public Task<AgentProposal?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.FirstOrDefault(proposal => proposal.Id == id));

        public Task<AgentProposal?> GetByRunIdAsync(Guid runId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.Where(proposal => proposal.RunId == runId).OrderByDescending(p => p.Version).FirstOrDefault());

        public Task AddAsync(AgentProposal proposal, CancellationToken cancellationToken = default)
        {
            Items.Add(proposal);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(AgentProposal proposal, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<int> CountByWorkspaceAndStatusAsync(
            Guid workspaceId,
            ProposalStatus status,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.Count(proposal => proposal.WorkspaceId == workspaceId && proposal.Status == status));

        public Task<IReadOnlyList<AgentProposal>> ListApprovedByWorkspaceAndKindAsync(
            Guid workspaceId,
            AgentKind kind,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AgentProposal>>([]);

        public Task<AgentProposal?> GetCurrentApprovedByWorkspaceAndKindAsync(
            Guid workspaceId,
            AgentKind kind,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<AgentProposal?>(null);

        public Task<IReadOnlyList<AgentProposal>> ListPendingByWorkspaceAsync(
            Guid workspaceId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AgentProposal>>(Items.Where(p => p.Status == ProposalStatus.PendingApproval).ToList());
    }
}
