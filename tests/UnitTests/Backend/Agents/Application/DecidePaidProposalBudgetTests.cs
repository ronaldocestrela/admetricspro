using System.Text.Json;
using Agents.Application.Abstractions;
using Agents.Application.Paid;
using Agents.Application.Proposals.Commands.DecideAgentProposal;
using Agents.Domain;
using Agents.Domain.Dossiers;
using Agents.Domain.Handoffs;
using Agents.Domain.Paid;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using NSubstitute;
using UnitTests.Backend.Agents;

namespace UnitTests.Backend.Agents.Application;

/// <summary>
/// Testes da aprovação de verba em propostas pagas (roadmap 03, fase 1.2).
/// </summary>
public sealed class DecidePaidProposalBudgetTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly Guid UserId = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private Guid _strategyId = PaidPlanPayloadFixtures.StrategyProposalId;

    private readonly InMemoryAgentProposalRepository _proposals = new();
    private readonly InMemoryClientDossierRepository _dossiers = new();
    private readonly InMemoryAgentHandoffRepository _handoffs = new();
    private readonly IAgentsUnitOfWork _unitOfWork = Substitute.For<IAgentsUnitOfWork>();
    private readonly ICurrentUserContext _currentUser = Substitute.For<ICurrentUserContext>();
    private readonly FakePaidCreativeResolver _creatives = new();
    private readonly FakePaidPlanWorkspaceContext _workspace = new();

    /// <summary>
    /// Inicializa o usuário autenticado.
    /// </summary>
    public DecidePaidProposalBudgetTests()
    {
        _currentUser.UserId.Returns(UserId);
        _currentUser.IsAuthenticated.Returns(true);
        _creatives.Accept(PaidPlanPayloadFixtures.OrganicPostId);
    }

    /// <summary>
    /// Aprovar PaidMeta com plano válido carimba a verba só dos itens ReadyToLaunch.
    /// </summary>
    [Theory]
    [InlineData(AgentKind.PaidMeta)]
    [InlineData(AgentKind.PaidGoogle)]
    [InlineData(AgentKind.PaidTikTok)]
    [InlineData(AgentKind.PaidBing)]
    public async Task Handle_AprovarPlanoPago_DeveCarimbarVerbaReadyToLaunch(AgentKind kind)
    {
        await SeedReadyWorkspaceAsync();
        var payload = PayloadFor(kind);
        var proposal = SeedPending(kind, payload);
        var handler = CreateHandler();

        var result = await handler.Handle(Approve(proposal.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        proposal.Status.Should().Be(ProposalStatus.Approved);
        using var document = JsonDocument.Parse(proposal.PayloadJson);
        var budget = document.RootElement.GetProperty("approvedBudget");
        budget.GetProperty("currency").GetString().Should().Be("BRL");
        budget.GetProperty("days").GetInt32().Should().Be(DateTime.DaysInMonth(DateTime.UtcNow.Year, DateTime.UtcNow.Month));
        var ids = budget.GetProperty("readyItemIds").EnumerateArray().Select(item => item.GetString()).ToArray();
        ids.Should().Equal(PaidPlanPayloadFixtures.ReadyCampaignId.ToString());
        ids.Should().NotContain(PaidPlanPayloadFixtures.RecommendationCampaignId.ToString());
        await _unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// JSON fake não vira verba aprovada.
    /// </summary>
    [Fact]
    public async Task Handle_AprovarPayloadFake_DeveFalharSemCommit()
    {
        await SeedReadyWorkspaceAsync();
        var proposal = SeedPending(AgentKind.PaidMeta, """{"schema":"agents.fake.v1"}""");
        var handler = CreateHandler();

        var result = await handler.Handle(Approve(proposal.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        proposal.Status.Should().Be(ProposalStatus.PendingApproval);
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Sem estratégia vigente a aprovação devolve Paid.StrategyRequired.
    /// </summary>
    [Fact]
    public async Task Handle_SemEstrategiaVigente_DeveRetornarStrategyRequired()
    {
        await SeedDossierAsync();
        var proposal = SeedPending(AgentKind.PaidMeta, PaidPlanPayloadFixtures.ValidMeta(strategyProposalId: _strategyId));
        var handler = CreateHandler();

        var result = await handler.Handle(Approve(proposal.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(PaidErrors.StrategyRequired.Code);
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Plano acima do teto não é aprovável.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoOrcamentoAcimaDoTeto_DeveRetornarBudgetAboveCap()
    {
        await SeedReadyWorkspaceAsync();
        var proposal = SeedPending(
            AgentKind.PaidMeta,
            PaidPlanPayloadFixtures.ValidMeta(dailyBudget: 500m, includeRecommendation: false, strategyProposalId: _strategyId));
        var handler = CreateHandler();

        var result = await handler.Handle(Approve(proposal.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(PaidErrors.BudgetAboveCap.Code);
        proposal.Status.Should().Be(ProposalStatus.PendingApproval);
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Aprovar um plano novo aposenta a verba anterior do mesmo kind.
    /// </summary>
    [Fact]
    public async Task Handle_AprovarNovoPlano_DeveAposentarVerbaAnterior()
    {
        await SeedReadyWorkspaceAsync();
        var previous = SeedPending(AgentKind.PaidMeta, PaidPlanPayloadFixtures.ValidMeta(strategyProposalId: _strategyId));
        previous.Approve(UserId, DateTime.UtcNow, "ok").IsSuccess.Should().BeTrue();
        var next = SeedPending(AgentKind.PaidMeta, PaidPlanPayloadFixtures.ValidMeta(dailyBudget: 40m, strategyProposalId: _strategyId));
        var handler = CreateHandler();

        var result = await handler.Handle(Approve(next.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        previous.Status.Should().Be(ProposalStatus.Superseded);
        next.Status.Should().Be(ProposalStatus.Approved);
        next.PayloadJson.Should().Contain("approvedBudget");
    }

    /// <summary>
    /// Recusar plano pago não carimba verba.
    /// </summary>
    [Fact]
    public async Task Handle_RecusarPlanoPago_NaoDeveCarimbarVerba()
    {
        await SeedReadyWorkspaceAsync();
        var proposal = SeedPending(AgentKind.PaidMeta, PaidPlanPayloadFixtures.ValidMeta(strategyProposalId: _strategyId));
        var handler = CreateHandler();

        var result = await handler.Handle(
            new DecideAgentProposalCommand(proposal.Id, WorkspaceId, AgentProposalDecision.Reject, "fora"),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        proposal.Status.Should().Be(ProposalStatus.Rejected);
        proposal.PayloadJson.Should().NotContain("approvedBudget");
    }

    private DecideAgentProposalCommandHandler CreateHandler() =>
        new(_proposals, _dossiers, _handoffs, _unitOfWork, _currentUser, _creatives, _workspace, TimeProvider.System);

    private async Task SeedReadyWorkspaceAsync()
    {
        await SeedDossierAsync();
        var strategy = AgentProposal.Create(WorkspaceId, AgentKind.Strategist, Guid.NewGuid(), """{"schema":"agents.strategy.v1"}""").Value;
        strategy.Approve(UserId, DateTime.UtcNow, "ok").IsSuccess.Should().BeTrue();
        _strategyId = strategy.Id;
        _proposals.Seed(strategy);
        _workspace.Connected = true;
        _workspace.Currency = "BRL";
        _workspace.Cap = 5000m;
    }

    private async Task SeedDossierAsync()
    {
        var created = ClientDossier.Create(
            WorkspaceId,
            "https://cliente.example/oferta",
            "Consultoria de tráfego pago",
            "Agências de médio porte no Brasil",
            5000m,
            [AcquisitionChannel.MetaAds, AcquisitionChannel.GoogleAds, AcquisitionChannel.TikTokAds, AcquisitionChannel.MicrosoftAds],
            "Brasil",
            "São Paulo",
            [],
            [],
            []);
        created.IsSuccess.Should().BeTrue();
        await _dossiers.AddAsync(created.Value, CancellationToken.None);
    }

    private AgentProposal SeedPending(AgentKind kind, string payload)
    {
        var proposal = AgentProposal.Create(WorkspaceId, kind, Guid.NewGuid(), payload).Value;
        _proposals.Seed(proposal);
        return proposal;
    }

    private static DecideAgentProposalCommand Approve(Guid proposalId) =>
        new(proposalId, WorkspaceId, AgentProposalDecision.Approve, "verba ok");

    private string PayloadFor(AgentKind kind)
    {
        var network = PaidAgentKinds.NetworkOf(kind) ?? AcquisitionChannel.MetaAds;
        return PaidPlanPayloadFixtures.ValidMeta(strategyProposalId: _strategyId)
            .Replace("\"MetaAds\"", $"\"{network}\"", StringComparison.Ordinal);
    }

    private sealed class FakePaidCreativeResolver : IPaidCreativeResolver
    {
        private readonly HashSet<Guid> _ids = [];

        public void Accept(Guid id) => _ids.Add(id);

        /// <inheritdoc />
        public Task<Result> ResolveAsync(Guid workspaceId, PaidCreativeReference creative, CancellationToken cancellationToken = default) =>
            Task.FromResult(_ids.Contains(creative.Id) ? Result.Success() : Result.Failure(PaidErrors.PlanInvalid));
    }

    private sealed class FakePaidPlanWorkspaceContext : IPaidPlanWorkspaceContext
    {
        public bool Connected { get; set; } = true;

        public string Currency { get; set; } = "BRL";

        public decimal? Cap { get; set; } = 5000m;

        /// <inheritdoc />
        public Task<PaidPlanWorkspaceSlice> GetAsync(
            Guid workspaceId,
            AcquisitionChannel network,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new PaidPlanWorkspaceSlice(Connected, Currency, Cap));
    }

    private sealed class InMemoryAgentProposalRepository : IAgentProposalRepository
    {
        private readonly List<AgentProposal> _items = [];

        public void Seed(params AgentProposal[] proposals) => _items.AddRange(proposals);

        public Task<AgentProposal?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.FirstOrDefault(proposal => proposal.Id == id));

        public Task<AgentProposal?> GetByRunIdAsync(Guid runId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.FirstOrDefault(proposal => proposal.RunId == runId));

        public Task AddAsync(AgentProposal proposal, CancellationToken cancellationToken = default)
        {
            _items.Add(proposal);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(AgentProposal proposal, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<int> CountByWorkspaceAndStatusAsync(Guid workspaceId, ProposalStatus status, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.Count(proposal => proposal.WorkspaceId == workspaceId && proposal.Status == status));

        public Task<IReadOnlyList<AgentProposal>> ListApprovedByWorkspaceAndKindAsync(
            Guid workspaceId,
            AgentKind kind,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AgentProposal>>(
                _items.Where(proposal => proposal.WorkspaceId == workspaceId && proposal.Kind == kind && proposal.Status == ProposalStatus.Approved).ToList());

        public Task<AgentProposal?> GetCurrentApprovedByWorkspaceAndKindAsync(
            Guid workspaceId,
            AgentKind kind,
            CancellationToken cancellationToken = default)
        {
            var current = AgentProposal.SelectCurrentApproved(
                _items.Where(proposal => proposal.WorkspaceId == workspaceId && proposal.Kind == kind));
            return Task.FromResult(current.IsSuccess ? current.Value : null);
        }

        public Task<IReadOnlyList<AgentProposal>> ListPendingByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AgentProposal>>(
                _items.Where(proposal => proposal.WorkspaceId == workspaceId && proposal.Status == ProposalStatus.PendingApproval).ToList());
    }

    private sealed class InMemoryClientDossierRepository : IClientDossierRepository
    {
        private readonly List<ClientDossier> _items = [];

        public Task<ClientDossier?> GetCurrentByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.LastOrDefault(item => item.WorkspaceId == workspaceId && item.Status == DossierStatus.Current));

        public Task<IReadOnlyList<ClientDossier>> ListCurrentAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ClientDossier>>(_items.Where(item => item.Status == DossierStatus.Current).ToList());

        public Task AddAsync(ClientDossier dossier, CancellationToken cancellationToken = default)
        {
            _items.Add(dossier);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(ClientDossier dossier, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class InMemoryAgentHandoffRepository : IAgentHandoffRepository
    {
        public Task<AgentHandoff?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<AgentHandoff?>(null);

        public Task<AgentHandoff?> GetCurrentByWorkspaceAndDestinationAsync(
            Guid workspaceId,
            AgentKind destinationKind,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<AgentHandoff?>(null);

        public Task<IReadOnlyList<AgentHandoff>> ListCurrentByWorkspaceAsync(
            Guid workspaceId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AgentHandoff>>([]);

        public Task<IReadOnlyList<AgentHandoff>> ListByWorkspaceAsync(
            Guid workspaceId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AgentHandoff>>([]);

        public Task AddAsync(AgentHandoff handoff, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task UpdateAsync(AgentHandoff handoff, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
