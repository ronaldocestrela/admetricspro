using Agents.Application.Abstractions;
using Agents.Application.Paid;
using Agents.Application.Proposals.Commands.DecideAgentProposal;
using Agents.Application.Proposals.DTOs;
using Agents.Domain;
using Agents.Domain.Dossiers;
using Agents.Domain.Handoffs;
using Agents.Domain.Paid;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Primitives;
using BuildingBlocks.Domain.Tenants;
using FluentAssertions;
using NSubstitute;
using UnitTests.Backend.Agents;
using Xunit;

namespace UnitTests.Backend.Agents.Application;

/// <summary>
/// Testes do comando <see cref="DecideAgentProposalCommandHandler"/> (Subfase 4.2).
/// </summary>
public sealed class DecideAgentProposalCommandTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly Guid OtherWorkspaceId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
    private static readonly Guid UserId = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private static readonly Guid RunId = Guid.Parse("a1b2c3d4-e5f6-7890-abcd-ef1234567890");

    private readonly InMemoryAgentProposalRepository _proposals = new();
    private readonly InMemoryClientDossierRepository _dossiers = new();
    private readonly InMemoryAgentHandoffRepository _handoffs = new();
    private readonly IAgentsUnitOfWork _unitOfWork = Substitute.For<IAgentsUnitOfWork>();
    private readonly ICurrentUserContext _currentUser = Substitute.For<ICurrentUserContext>();

    /// <summary>
    /// Inicializa o usuário autenticado usado na decisão.
    /// </summary>
    public DecideAgentProposalCommandTests()
    {
        _currentUser.UserId.Returns(UserId);
        _currentUser.UserEmail.Returns("gestor@agencia.test");
        _currentUser.IsAuthenticated.Returns(true);
    }

    /// <summary>
    /// O comando exige agents.proposal.decide no workspace informado.
    /// </summary>
    [Fact]
    public void Command_DeveExigirPermissaoAgentsProposalDecide()
    {
        var attribute = typeof(DecideAgentProposalCommand)
            .GetCustomAttributes(typeof(RequireTenantPermissionAttribute), inherit: true)
            .Cast<RequireTenantPermissionAttribute>()
            .Single();

        attribute.Permission.Should().Be(TenantPermission.AgentsProposalDecide);
        attribute.WorkspaceIdProperty.Should().Be(nameof(DecideAgentProposalCommand.WorkspaceId));
    }

    /// <summary>
    /// Workspace vazio falha sem consultar o repositório nem commitar.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoWorkspaceVazio_DeveFalharSemRepositorioNemCommit()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            ApproveCommand(Guid.NewGuid()) with { WorkspaceId = Guid.Empty },
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
        _proposals.GetByIdCalls.Should().Be(0);
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Aprovar pendente grava a decisão com usuário, instante UTC e comentário opcional, e commita uma vez.
    /// </summary>
    [Fact]
    public async Task Handle_AprovarPendente_DeveGravarDecisaoECommitarUmaVez()
    {
        var proposal = SeedPending(WorkspaceId);
        var handler = CreateHandler();
        var before = DateTime.UtcNow.AddSeconds(-2);

        var result = await handler.Handle(ApproveCommand(proposal.Id, "  pode seguir  "), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ProposalId.Should().Be(proposal.Id);
        result.Value.WorkspaceId.Should().Be(WorkspaceId);
        result.Value.Status.Should().Be(ProposalStatus.Approved);
        result.Value.DecidedByUserId.Should().Be(UserId);
        result.Value.DecidedAtUtc.Should().BeOnOrAfter(before);
        result.Value.DecidedAtUtc.Kind.Should().Be(DateTimeKind.Utc);
        result.Value.Comment.Should().Be("pode seguir");
        result.Value.Version.Should().Be(1);
        result.Value.AgentKind.Should().Be(AgentKind.Seo);
        result.Value.RunId.Should().Be(RunId);
        proposal.Status.Should().Be(ProposalStatus.Approved);
        proposal.Decision.Should().NotBeNull();
        proposal.Decision!.DecidedByUserId.Should().Be(UserId);
        _proposals.UpdateCalls.Should().Be(1);
        await _unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
        AssertDtoHasNoPayloadFields();
    }

    /// <summary>
    /// Aprovar sem comentário também grava a decisão.
    /// </summary>
    [Fact]
    public async Task Handle_AprovarSemComentario_DeveAceitar()
    {
        var proposal = SeedPending(WorkspaceId);
        var handler = CreateHandler();

        var result = await handler.Handle(ApproveCommand(proposal.Id, comment: null), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Comment.Should().BeNull();
        proposal.Status.Should().Be(ProposalStatus.Approved);
        await _unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Recusar sem comentário falha e não commita.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Handle_RecusarSemComentario_DeveFalharSemCommit(string? comment)
    {
        var proposal = SeedPending(WorkspaceId);
        var handler = CreateHandler();

        var result = await handler.Handle(RejectCommand(proposal.Id, comment), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.RejectCommentRequired.Code);
        proposal.Status.Should().Be(ProposalStatus.PendingApproval);
        proposal.Decision.Should().BeNull();
        _proposals.UpdateCalls.Should().Be(0);
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Recusar com comentário grava Rejected e commita.
    /// </summary>
    [Fact]
    public async Task Handle_RecusarComComentario_DeveGravarRejected()
    {
        var proposal = SeedPending(WorkspaceId);
        var handler = CreateHandler();

        var result = await handler.Handle(RejectCommand(proposal.Id, "fora do briefing"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(ProposalStatus.Rejected);
        result.Value.Comment.Should().Be("fora do briefing");
        proposal.Status.Should().Be(ProposalStatus.Rejected);
        await _unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Decidir proposta já aprovada, recusada ou substituída falha com Agents.ProposalSuperseded.
    /// </summary>
    [Theory]
    [InlineData(ProposalStatus.Approved)]
    [InlineData(ProposalStatus.Rejected)]
    [InlineData(ProposalStatus.Superseded)]
    public async Task Handle_QuandoJaDecidida_DeveRetornarProposalSuperseded(ProposalStatus status)
    {
        var proposal = SeedInStatus(WorkspaceId, status);
        var handler = CreateHandler();

        var result = await handler.Handle(ApproveCommand(proposal.Id, "de novo"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.ProposalSuperseded.Code);
        result.Error.Type.Should().Be(ErrorType.Conflict);
        proposal.Status.Should().Be(status);
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Proposta inexistente devolve Agents.ProposalNotFound.
    /// </summary>
    [Fact]
    public async Task Handle_SemLinha_DeveRetornarProposalNotFound()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(ApproveCommand(Guid.NewGuid()), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.ProposalNotFound.Code);
        result.Error.Type.Should().Be(ErrorType.NotFound);
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Proposta de outro workspace devolve Agents.ProposalNotFound e não vaza a existência.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoPropostaDeOutroWorkspace_DeveRetornarProposalNotFound()
    {
        var proposal = SeedPending(OtherWorkspaceId);
        var handler = CreateHandler();

        var result = await handler.Handle(ApproveCommand(proposal.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.ProposalNotFound.Code);
        proposal.Status.Should().Be(ProposalStatus.PendingApproval);
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Aprovar uma pendente aposenta a Approved anterior do mesmo workspace e kind no mesmo commit.
    /// </summary>
    [Fact]
    public async Task Handle_AprovarNova_DeveAposentarAprovadaAnteriorNoMesmoCommit()
    {
        var previous = SeedApproved(WorkspaceId, AgentKind.Seo);
        var next = SeedPending(WorkspaceId, AgentKind.Seo, Guid.NewGuid());
        var handler = CreateHandler();

        var result = await handler.Handle(ApproveCommand(next.Id, "substitui"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        next.Status.Should().Be(ProposalStatus.Approved);
        previous.Status.Should().Be(ProposalStatus.Superseded);
        previous.Decision.Should().NotBeNull();
        previous.Decision!.Comment.Should().Be("ok");
        _proposals.UpdateCalls.Should().Be(2);
        await _unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Aprovar Seo não aposenta a vigente de outro kind nem de outro workspace.
    /// </summary>
    [Fact]
    public async Task Handle_Aprovar_NaoAposentaOutroKindNemOutroWorkspace()
    {
        var geo = SeedApproved(WorkspaceId, AgentKind.Geo);
        var otherWorkspace = SeedApproved(OtherWorkspaceId, AgentKind.Seo);
        var seo = SeedPending(WorkspaceId, AgentKind.Seo, Guid.NewGuid());
        var handler = CreateHandler();

        var result = await handler.Handle(ApproveCommand(seo.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        seo.Status.Should().Be(ProposalStatus.Approved);
        geo.Status.Should().Be(ProposalStatus.Approved);
        otherWorkspace.Status.Should().Be(ProposalStatus.Approved);
        await _unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Recusar uma pendente não altera a proposta aprovada vigente.
    /// </summary>
    [Fact]
    public async Task Handle_Recusar_NaoAlteraAprovadaVigente()
    {
        var current = SeedApproved(WorkspaceId, AgentKind.Seo);
        var pending = SeedPending(WorkspaceId, AgentKind.Seo, Guid.NewGuid());
        var handler = CreateHandler();

        var result = await handler.Handle(RejectCommand(pending.Id, "fora do briefing"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        pending.Status.Should().Be(ProposalStatus.Rejected);
        current.Status.Should().Be(ProposalStatus.Approved);
        current.Decision.Should().NotBeNull();
        await _unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
        _handoffs.All.Should().BeEmpty();
    }

    /// <summary>
    /// Aprovar Strategist com Meta Ads em papel Paid grava SocialIdeation e PaidMeta no mesmo commit.
    /// </summary>
    [Fact]
    public async Task Handle_AprovarStrategist_DeveGravarHandoffsNoMesmoCommit()
    {
        await SeedDossierAsync(AcquisitionChannel.OrganicInstagram, AcquisitionChannel.MetaAds);
        var proposal = SeedPending(
            WorkspaceId,
            AgentKind.Strategist,
            Guid.NewGuid(),
            StrategyPayloadFixtures.OrganicInstagramAndPaidMeta());
        var handler = CreateHandler();

        var result = await handler.Handle(ApproveCommand(proposal.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        proposal.Status.Should().Be(ProposalStatus.Approved);
        _handoffs.All.Should().HaveCount(2);
        _handoffs.All.Select(handoff => handoff.DestinationKind)
            .Should().Equal(AgentKind.SocialIdeation, AgentKind.PaidMeta);
        _handoffs.All.Should().OnlyContain(handoff =>
            handoff.WorkspaceId == WorkspaceId
            && handoff.SourceProposalId == proposal.Id
            && handoff.Status == HandoffStatus.Current);
        await _unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Aprovar Strategist com Meta Ads em papel Organic grava só SocialIdeation.
    /// </summary>
    [Fact]
    public async Task Handle_AprovarStrategist_MetaAdsOrganic_NaoDeveAbrirPaidMeta()
    {
        await SeedDossierAsync(AcquisitionChannel.OrganicInstagram, AcquisitionChannel.MetaAds);
        var proposal = SeedPending(
            WorkspaceId,
            AgentKind.Strategist,
            Guid.NewGuid(),
            StrategyPayloadFixtures.OrganicInstagramAndOrganicMeta());
        var handler = CreateHandler();

        var result = await handler.Handle(ApproveCommand(proposal.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        proposal.Status.Should().Be(ProposalStatus.Approved);
        _handoffs.All.Should().ContainSingle()
            .Which.DestinationKind.Should().Be(AgentKind.SocialIdeation);
        _handoffs.All.Should().NotContain(handoff => handoff.DestinationKind == AgentKind.PaidMeta);
        await _unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Recusar Strategist não grava handoff.
    /// </summary>
    [Fact]
    public async Task Handle_RecusarStrategist_NaoDeveGravarHandoff()
    {
        await SeedDossierAsync(AcquisitionChannel.MetaAds);
        var proposal = SeedPending(
            WorkspaceId,
            AgentKind.Strategist,
            Guid.NewGuid(),
            StrategyPayloadFixtures.PaidOnly(AcquisitionChannel.MetaAds));
        var handler = CreateHandler();

        var result = await handler.Handle(RejectCommand(proposal.Id, "fora do briefing"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        proposal.Status.Should().Be(ProposalStatus.Rejected);
        _handoffs.All.Should().BeEmpty();
        await _unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Aprovar Seo não grava handoff.
    /// </summary>
    [Fact]
    public async Task Handle_AprovarSeo_NaoDeveGravarHandoff()
    {
        await SeedDossierAsync(AcquisitionChannel.MetaAds);
        var proposal = SeedPending(WorkspaceId);
        var handler = CreateHandler();

        var result = await handler.Handle(ApproveCommand(proposal.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _handoffs.All.Should().BeEmpty();
        await _unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Aprovar nova estratégia marca os handoffs vigentes da anterior como Stale e abre os novos.
    /// </summary>
    [Fact]
    public async Task Handle_AprovarNovaStrategist_DeveMarcarHandoffsAnterioresComoStale()
    {
        await SeedDossierAsync(AcquisitionChannel.GoogleAds);
        var previous = SeedApproved(
            WorkspaceId,
            AgentKind.Strategist,
            StrategyPayloadFixtures.PaidOnly(AcquisitionChannel.GoogleAds));
        var previousHandoffs = AgentHandoff.OpenFromApprovedStrategy(
            previous,
            (await _dossiers.GetCurrentByWorkspaceAsync(WorkspaceId))!,
            DateTime.UtcNow).Value;
        foreach (var handoff in previousHandoffs)
        {
            await _handoffs.AddAsync(handoff);
        }

        var next = SeedPending(
            WorkspaceId,
            AgentKind.Strategist,
            Guid.NewGuid(),
            StrategyPayloadFixtures.PaidOnly(AcquisitionChannel.GoogleAds));
        var handler = CreateHandler();

        var result = await handler.Handle(ApproveCommand(next.Id, "substitui"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        previous.Status.Should().Be(ProposalStatus.Superseded);
        previousHandoffs.Should().OnlyContain(handoff => handoff.Status == HandoffStatus.Stale);
        var current = _handoffs.All.Where(handoff => handoff.Status == HandoffStatus.Current).ToList();
        current.Select(handoff => handoff.DestinationKind)
            .Should().Equal(AgentKind.SocialIdeation, AgentKind.PaidGoogle);
        current.Should().OnlyContain(handoff => handoff.SourceProposalId == next.Id);
        await _unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Sem dossiê vigente, aprovar Strategist falha e não commita.
    /// </summary>
    [Fact]
    public async Task Handle_AprovarStrategistSemDossie_DeveRetornarDossierNotFoundSemCommit()
    {
        var proposal = SeedPending(
            WorkspaceId,
            AgentKind.Strategist,
            Guid.NewGuid(),
            StrategyPayloadFixtures.PaidOnly(AcquisitionChannel.MetaAds));
        var handler = CreateHandler();

        var result = await handler.Handle(ApproveCommand(proposal.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.DossierNotFound.Code);
        proposal.Status.Should().Be(ProposalStatus.PendingApproval);
        proposal.Decision.Should().BeNull();
        _handoffs.All.Should().BeEmpty();
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Payload Strategist fora de agents.strategy.v1 falha e não commita.
    /// </summary>
    [Fact]
    public async Task Handle_AprovarStrategistPayloadInvalido_DeveRetornarProposalInvalidSemCommit()
    {
        await SeedDossierAsync(AcquisitionChannel.MetaAds);
        var proposal = SeedPending(WorkspaceId, AgentKind.Strategist, Guid.NewGuid());
        var handler = CreateHandler();

        var result = await handler.Handle(ApproveCommand(proposal.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.ProposalInvalid.Code);
        proposal.Status.Should().Be(ProposalStatus.PendingApproval);
        proposal.Decision.Should().BeNull();
        _handoffs.All.Should().BeEmpty();
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    private DecideAgentProposalCommandHandler CreateHandler() =>
        new(
            _proposals,
            _dossiers,
            _handoffs,
            _unitOfWork,
            _currentUser,
            new NoOpPaidCreativeResolver(),
            new FixedPaidPlanWorkspaceContext(),
            TimeProvider.System);

    private sealed class NoOpPaidCreativeResolver : IPaidCreativeResolver
    {
        public Task<Result> ResolveAsync(
            Guid workspaceId,
            PaidCreativeReference creative,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success());
    }

    private sealed class FixedPaidPlanWorkspaceContext : IPaidPlanWorkspaceContext
    {
        public Task<PaidPlanWorkspaceSlice> GetAsync(
            Guid workspaceId,
            AcquisitionChannel network,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new PaidPlanWorkspaceSlice(true, "BRL", null));
    }

    private async Task SeedDossierAsync(params AcquisitionChannel[] channels)
    {
        var created = ClientDossier.Create(
            WorkspaceId,
            "https://cliente.example/oferta",
            "Consultoria de tráfego pago",
            "Agências de médio porte no Brasil",
            5000m,
            channels,
            "Brasil",
            "São Paulo",
            [],
            [],
            []);
        created.IsSuccess.Should().BeTrue();
        await _dossiers.AddAsync(created.Value, CancellationToken.None);
    }

    private AgentProposal SeedPending(Guid workspaceId) =>
        SeedPending(workspaceId, AgentKind.Seo, RunId);

    private AgentProposal SeedPending(Guid workspaceId, AgentKind kind, Guid runId) =>
        SeedPending(workspaceId, kind, runId, """{"schema":"agents.fake.v1"}""");

    private AgentProposal SeedPending(Guid workspaceId, AgentKind kind, Guid runId, string payloadJson)
    {
        var proposal = AgentProposal.Create(workspaceId, kind, runId, payloadJson).Value;
        _proposals.Seed(proposal);
        return proposal;
    }

    private AgentProposal SeedApproved(Guid workspaceId, AgentKind kind) =>
        SeedApproved(workspaceId, kind, """{"schema":"agents.fake.v1"}""");

    private AgentProposal SeedApproved(Guid workspaceId, AgentKind kind, string payloadJson)
    {
        var proposal = SeedPending(workspaceId, kind, Guid.NewGuid(), payloadJson);
        proposal.Approve(UserId, DateTime.UtcNow, "ok").IsSuccess.Should().BeTrue();
        return proposal;
    }

    private AgentProposal SeedInStatus(Guid workspaceId, ProposalStatus status)
    {
        var proposal = SeedPending(workspaceId);
        switch (status)
        {
            case ProposalStatus.Approved:
                proposal.Approve(UserId, DateTime.UtcNow, "ok").IsSuccess.Should().BeTrue();
                break;
            case ProposalStatus.Rejected:
                proposal.Reject(UserId, DateTime.UtcNow, "não").IsSuccess.Should().BeTrue();
                break;
            case ProposalStatus.Superseded:
                proposal.Supersede("{}").IsSuccess.Should().BeTrue();
                break;
        }

        return proposal;
    }

    private static DecideAgentProposalCommand ApproveCommand(Guid proposalId, string? comment = "segue") =>
        new(proposalId, WorkspaceId, AgentProposalDecision.Approve, comment);

    private static DecideAgentProposalCommand RejectCommand(Guid proposalId, string? comment) =>
        new(proposalId, WorkspaceId, AgentProposalDecision.Reject, comment);

    private static void AssertDtoHasNoPayloadFields()
    {
        var names = typeof(AgentProposalDecisionDto).GetProperties().Select(property => property.Name).ToArray();
        names.Should().NotContain(["PayloadJson", "Payload", "Prompt", "RawResponse", "ModelResponse"]);
    }

    private sealed class InMemoryAgentProposalRepository : IAgentProposalRepository
    {
        private readonly List<AgentProposal> _items = [];

        public int GetByIdCalls { get; private set; }

        public int UpdateCalls { get; private set; }

        public void Seed(params AgentProposal[] proposals) => _items.AddRange(proposals);

        /// <inheritdoc />
        public Task<AgentProposal?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            GetByIdCalls++;
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_items.FirstOrDefault(proposal => proposal.Id == id));
        }

        /// <inheritdoc />
        public Task<AgentProposal?> GetByRunIdAsync(Guid runId, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_items
                .Where(proposal => proposal.RunId == runId)
                .OrderByDescending(proposal => proposal.Version)
                .FirstOrDefault());
        }

        /// <inheritdoc />
        public Task AddAsync(AgentProposal proposal, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _items.Add(proposal);
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task UpdateAsync(AgentProposal proposal, CancellationToken cancellationToken = default)
        {
            UpdateCalls++;
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task<int> CountByWorkspaceAndStatusAsync(
            Guid workspaceId,
            ProposalStatus status,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.Count(proposal => proposal.WorkspaceId == workspaceId && proposal.Status == status));

        /// <inheritdoc />
        public Task<IReadOnlyList<AgentProposal>> ListApprovedByWorkspaceAndKindAsync(
            Guid workspaceId,
            AgentKind kind,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<AgentProposal> approved = _items
                .Where(proposal =>
                    proposal.WorkspaceId == workspaceId
                    && proposal.Kind == kind
                    && proposal.Status == ProposalStatus.Approved)
                .ToList();
            return Task.FromResult(approved);
        }

        /// <inheritdoc />
        public Task<AgentProposal?> GetCurrentApprovedByWorkspaceAndKindAsync(
            Guid workspaceId,
            AgentKind kind,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var current = AgentProposal.SelectCurrentApproved(
                _items.Where(proposal => proposal.WorkspaceId == workspaceId && proposal.Kind == kind));
            return Task.FromResult(current.IsSuccess ? current.Value : null);
        }

        /// <inheritdoc />
        public Task<IReadOnlyList<AgentProposal>> ListPendingByWorkspaceAsync(
            Guid workspaceId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<AgentProposal> pending = _items
                .Where(proposal => proposal.WorkspaceId == workspaceId && proposal.Status == ProposalStatus.PendingApproval)
                .ToList();
            return Task.FromResult(pending);
        }
    }

    private sealed class InMemoryClientDossierRepository : IClientDossierRepository
    {
        private readonly List<ClientDossier> _items = [];

        /// <inheritdoc />
        public Task<ClientDossier?> GetCurrentByWorkspaceAsync(
            Guid workspaceId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ClientDossier? current = null;
            foreach (var item in _items)
            {
                if (item.WorkspaceId != workspaceId || item.Status != DossierStatus.Current)
                {
                    continue;
                }

                if (current is null || item.Version > current.Version)
                {
                    current = item;
                }
            }

            return Task.FromResult(current);
        }

        /// <inheritdoc />
        public Task<IReadOnlyList<ClientDossier>> ListCurrentAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<ClientDossier> current = _items
                .Where(item => item.Status == DossierStatus.Current)
                .ToList();
            return Task.FromResult(current);
        }

        /// <inheritdoc />
        public Task AddAsync(ClientDossier dossier, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _items.Add(dossier);
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task UpdateAsync(ClientDossier dossier, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }

    private sealed class InMemoryAgentHandoffRepository : IAgentHandoffRepository
    {
        private readonly List<AgentHandoff> _items = [];

        public IReadOnlyList<AgentHandoff> All => _items;

        /// <inheritdoc />
        public Task<AgentHandoff?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_items.FirstOrDefault(handoff => handoff.Id == id));
        }

        /// <inheritdoc />
        public Task<AgentHandoff?> GetCurrentByWorkspaceAndDestinationAsync(
            Guid workspaceId,
            AgentKind destinationKind,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_items.FirstOrDefault(handoff =>
                handoff.WorkspaceId == workspaceId
                && handoff.DestinationKind == destinationKind
                && handoff.Status == HandoffStatus.Current));
        }

        /// <inheritdoc />
        public Task<IReadOnlyList<AgentHandoff>> ListCurrentByWorkspaceAsync(
            Guid workspaceId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<AgentHandoff> current = _items
                .Where(handoff => handoff.WorkspaceId == workspaceId && handoff.Status == HandoffStatus.Current)
                .ToList();
            return Task.FromResult(current);
        }

        /// <inheritdoc />
        public Task<IReadOnlyList<AgentHandoff>> ListByWorkspaceAsync(
            Guid workspaceId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<AgentHandoff> listed = _items
                .Where(handoff => handoff.WorkspaceId == workspaceId)
                .ToList();
            return Task.FromResult(listed);
        }

        /// <inheritdoc />
        public Task AddAsync(AgentHandoff handoff, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _items.Add(handoff);
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task UpdateAsync(AgentHandoff handoff, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }
}
