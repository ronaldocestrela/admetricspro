using Agents.Application.Abstractions;
using Agents.Application.Proposals;
using Agents.Application.Runs;
using Agents.Application.Runs.Commands.ExecuteAgentRun;
using Agents.Domain;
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
using SiteIntelligence.Application.Reports;
using SiteIntelligence.Application.Reports.Commands.DiscardSiteReport;
using SiteIntelligence.Application.Reports.Commands.RecordSiteReport;
using SiteIntelligence.Domain.Reports;
using WebApi.AgentsRuns;

namespace UnitTests.Backend.SiteIntelligence.Application;

/// <summary>
/// Caso de uso coordenado: corrida Seo grava relatório e proposta com o mesmo reportId (Subfase 1.3).
/// </summary>
public sealed class SeoRunSiteReportProposalTests
{
    /// <summary>
    /// Completar uma corrida Seo deixa SiteReport Recorded e AgentProposal cujo JSON cita o reportId.
    /// </summary>
    [Fact]
    public async Task Execute_QuandoSeo_DeveGravarRelatorioEPropostaComReportId()
    {
        var harness = Harness.Create();
        var run = harness.SeedQueuedSeo();

        var result = await harness.Execute.Handle(new ExecuteAgentRunCommand(run.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        run.Status.Should().Be(AgentRunStatus.Succeeded);
        harness.Reports.Items.Should().ContainSingle();
        var report = harness.Reports.Items[0];
        report.RunId.Should().Be(run.Id);
        report.WorkspaceId.Should().Be(run.WorkspaceId);
        report.Kind.Should().Be(SiteReportKind.Seo);
        report.Status.Should().Be(SiteReportStatus.Recorded);
        harness.Proposals.Items.Should().ContainSingle();
        var proposal = harness.Proposals.Items[0];
        proposal.Status.Should().Be(ProposalStatus.PendingApproval);
        proposal.PayloadJson.Should().Contain(report.Id.ToString("D"));
        proposal.RunId.Should().Be(run.Id);
    }

    /// <summary>
    /// Gate que recusa o JSON falha a corrida, não grava proposta e descarta o relatório.
    /// </summary>
    [Fact]
    public async Task Execute_QuandoGateRecusa_DeveDescartarRelatorioSemProposta()
    {
        var harness = Harness.Create(gateAccepts: false);
        var run = harness.SeedQueuedSeo();

        var result = await harness.Execute.Handle(new ExecuteAgentRunCommand(run.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Agents.ProposalInvalid");
        run.Status.Should().Be(AgentRunStatus.Failed);
        harness.Proposals.Items.Should().BeEmpty();
        harness.Reports.Items.Should().ContainSingle();
        harness.Reports.Items[0].Status.Should().Be(SiteReportStatus.Discarded);
    }

    private sealed class Harness
    {
        public InMemorySiteReportRepository Reports { get; private init; } = null!;
        public InMemoryProposalBag Proposals { get; private init; } = null!;
        public ExecuteAgentRunCommandHandler Execute { get; private init; } = null!;

        public static Harness Create(bool gateAccepts = true)
        {
            var reports = new InMemorySiteReportRepository();
            var unitOfWork = Substitute.For<ISiteIntelligenceUnitOfWork>();
            unitOfWork.CommitAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(1));
            var store = new SiteReportStore(reports, unitOfWork);
            var record = new RecordSiteReportCommandHandler(store);
            var discard = new DiscardSiteReportCommandHandler(store);
            var bus = new DispatchingCommandBus(record, discard);
            var executor = new HostAgentRunExecutor(bus, new FakeAgentRunExecutor());

            var runs = new InMemoryRunBag();
            var proposals = new InMemoryProposalBag();
            var agentsUow = Substitute.For<IAgentsUnitOfWork>();
            agentsUow.CommitAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(1));
            IProposalGateRegistry gates = gateAccepts
                ? ProposalGateRegistry.CreateDefault()
                : new ProposalGateRegistry(new Dictionary<AgentKind, IProposalGate>
                {
                    [AgentKind.Seo] = new RejectingGate(),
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
            };
        }

        public InMemoryRunBag Runs { get; private init; } = null!;

        public AgentRun SeedQueuedSeo()
        {
            var run = AgentRun.Queue(Guid.NewGuid(), AgentKind.Seo, "coord-key", Guid.NewGuid()).Value;
            Runs.Add(run);
            return run;
        }
    }

    private sealed class DispatchingCommandBus(
        RecordSiteReportCommandHandler record,
        DiscardSiteReportCommandHandler discard) : ICommandBus
    {
        public Task<Result> SendAsync(ICommand command, CancellationToken cancellationToken = default) =>
            command switch
            {
                DiscardSiteReportCommand discardCommand => discard.Handle(discardCommand, cancellationToken),
                _ => Task.FromResult(Result.Failure(Error.Failure("Test.UnknownCommand", "Comando não mapeado."))),
            };

        public Task<Result<TResponse>> SendAsync<TResponse>(
            ICommand<TResponse> command,
            CancellationToken cancellationToken = default) =>
            command switch
            {
                RecordSiteReportCommand recordCommand => Cast<TResponse>(record.Handle(recordCommand, cancellationToken)),
                _ => Task.FromResult(Result<TResponse>.Failure(Error.Failure("Test.UnknownCommand", "Comando não mapeado."))),
            };

        public Task<Result<TResponse>> QueryAsync<TResponse>(
            IQuery<TResponse> query,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<TResponse>.Failure(Error.Failure("Test.UnknownQuery", "Consulta não mapeada.")));

        public Task<Result<TResponse>> SendAsync<TResponse>(
            IQuery<TResponse> query,
            CancellationToken cancellationToken = default) =>
            QueryAsync(query, cancellationToken);

        private static async Task<Result<TResponse>> Cast<TResponse>(Task<Result<Guid>> task)
        {
            var result = await task;
            if (result.IsFailure)
            {
                return Result<TResponse>.Failure(result.Error);
            }

            return Result<TResponse>.Success((TResponse)(object)result.Value);
        }
    }

    private sealed class RejectingGate : IProposalGate
    {
        public Result<ProposalDocument> Evaluate(string payloadJson) =>
            Result<ProposalDocument>.Failure(AgentsErrors.ProposalInvalid);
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
