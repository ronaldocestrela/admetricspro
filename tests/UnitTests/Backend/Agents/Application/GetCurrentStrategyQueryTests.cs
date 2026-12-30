using Agents.Application.Abstractions;
using Agents.Application.Strategy.Queries.GetCurrentStrategy;
using Agents.Contracts.Strategy;
using Agents.Domain;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Primitives;
using BuildingBlocks.Domain.Tenants;
using FluentAssertions;
using UnitTests.Backend.Agents;
using Xunit;

namespace UnitTests.Backend.Agents.Application;

/// <summary>
/// Testes da consulta <see cref="GetCurrentStrategyQuery"/> (roadmap 01, fase 6).
/// </summary>
public sealed class GetCurrentStrategyQueryTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly Guid OtherWorkspaceId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
    private static readonly Guid UserId = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private static readonly DateTime DecidedAtUtc = new(2026, 12, 29, 18, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// A consulta exige agents.read no workspace informado.
    /// </summary>
    [Fact]
    public void Query_DeveExigirPermissaoAgentsRead()
    {
        var attribute = typeof(GetCurrentStrategyQuery)
            .GetCustomAttributes(typeof(RequireTenantPermissionAttribute), inherit: true)
            .Cast<RequireTenantPermissionAttribute>()
            .Single();

        attribute.Permission.Should().Be(TenantPermission.AgentsRead);
        attribute.WorkspaceIdProperty.Should().Be(nameof(GetCurrentStrategyQuery.WorkspaceId));
    }

    /// <summary>
    /// Workspace vazio não consulta o repositório.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoWorkspaceVazio_DeveFalharSemRepositorio()
    {
        var proposals = new InMemoryAgentProposalRepository();
        var handler = new GetCurrentStrategyQueryHandler(proposals);

        var result = await handler.Handle(new GetCurrentStrategyQuery(Guid.Empty), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
        proposals.GetCurrentCalls.Should().Be(0);
    }

    /// <summary>
    /// Sem estratégia aprovada devolve Agents.ProposalNotFound.
    /// </summary>
    [Fact]
    public async Task Handle_SemVigente_DeveRetornarProposalNotFound()
    {
        var pending = AgentProposal.Create(
            WorkspaceId,
            AgentKind.Strategist,
            Guid.NewGuid(),
            StrategyPayloadFixtures.OrganicInstagramAndPaidMeta()).Value;
        var proposals = new InMemoryAgentProposalRepository();
        proposals.Seed(pending);
        var handler = new GetCurrentStrategyQueryHandler(proposals);

        var result = await handler.Handle(new GetCurrentStrategyQuery(WorkspaceId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.ProposalNotFound.Code);
        result.Error.Type.Should().Be(ErrorType.NotFound);
    }

    /// <summary>
    /// A vigente de outro workspace não vaza e devolve o mesmo código.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoVigenteDeOutroWorkspace_DeveRetornarProposalNotFound()
    {
        var other = SeedApproved(OtherWorkspaceId, StrategyPayloadFixtures.OrganicInstagramAndPaidMeta());
        var proposals = new InMemoryAgentProposalRepository();
        proposals.Seed(other);
        var handler = new GetCurrentStrategyQueryHandler(proposals);

        var result = await handler.Handle(new GetCurrentStrategyQuery(WorkspaceId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.ProposalNotFound.Code);
    }

    /// <summary>
    /// A vigente válida devolve o DTO tipado com funil, mix e plano, sem prompt.
    /// </summary>
    [Fact]
    public async Task Handle_ComVigente_DeveDevolverDtoTipado()
    {
        var approved = SeedApproved(WorkspaceId, StrategyPayloadFixtures.OrganicInstagramAndPaidMeta());
        var proposals = new InMemoryAgentProposalRepository();
        proposals.Seed(approved);
        var handler = new GetCurrentStrategyQueryHandler(proposals);

        var result = await handler.Handle(new GetCurrentStrategyQuery(WorkspaceId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.StrategyProposalId.Should().Be(approved.Id);
        result.Value.WorkspaceId.Should().Be(WorkspaceId);
        result.Value.Version.Should().Be(1);
        result.Value.DecidedAtUtc.Should().Be(DecidedAtUtc);
        result.Value.Schema.Should().Be("agents.strategy.v1");
        result.Value.Offer.Should().Be("Consultoria de tráfego pago");
        result.Value.Icp.Should().Be("Agências de médio porte no Brasil");
        result.Value.Funnel.Attract.Action.Should().Be("Publicar prova orgânica semanal");
        result.Value.ChannelMix.Should().Contain(item => item.Channel == "MetaAds" && item.Role == "Paid");
        result.Value.Messages.Capture.Should().Be("Convide para o diagnóstico.");
        result.Value.Plan.D30.Should().ContainSingle(item => item.Owner == "Agency");
        result.Value.Gaps.Should().Contain("brandVoice");
        result.Value.Input.DossierVersion.Should().Be(1);
        AssertDtoHasNoSecretFields();
    }

    /// <summary>
    /// Payload da vigente que não parseia devolve Agents.ProposalInvalid.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoPayloadInvalido_DeveRetornarProposalInvalid()
    {
        var approved = SeedApproved(WorkspaceId, """{"schema":"agents.fake.v1"}""");
        var proposals = new InMemoryAgentProposalRepository();
        proposals.Seed(approved);
        var handler = new GetCurrentStrategyQueryHandler(proposals);

        var result = await handler.Handle(new GetCurrentStrategyQuery(WorkspaceId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.ProposalInvalid.Code);
    }

    private static AgentProposal SeedApproved(Guid workspaceId, string payload)
    {
        var proposal = AgentProposal.Create(workspaceId, AgentKind.Strategist, Guid.NewGuid(), payload).Value;
        proposal.Approve(UserId, DecidedAtUtc, "ok").IsSuccess.Should().BeTrue();
        return proposal;
    }

    private static void AssertDtoHasNoSecretFields()
    {
        var names = typeof(CurrentStrategyDto).GetProperties().Select(property => property.Name).ToArray();
        names.Should().Contain("StrategyProposalId");
        names.Should().NotContain(["Prompt", "RawResponse", "ModelResponse", "ForbiddenTermsSnapshot", "PayloadJson"]);
    }

    private sealed class InMemoryAgentProposalRepository : IAgentProposalRepository
    {
        private readonly List<AgentProposal> _items = [];

        public int GetCurrentCalls { get; private set; }

        public void Seed(params AgentProposal[] proposals) => _items.AddRange(proposals);

        /// <inheritdoc />
        public Task<AgentProposal?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.FirstOrDefault(proposal => proposal.Id == id));

        /// <inheritdoc />
        public Task<AgentProposal?> GetByRunIdAsync(Guid runId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.Where(proposal => proposal.RunId == runId).OrderByDescending(proposal => proposal.Version).FirstOrDefault());

        /// <inheritdoc />
        public Task AddAsync(AgentProposal proposal, CancellationToken cancellationToken = default)
        {
            _items.Add(proposal);
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task UpdateAsync(AgentProposal proposal, CancellationToken cancellationToken = default) => Task.CompletedTask;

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
            GetCurrentCalls++;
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
}
