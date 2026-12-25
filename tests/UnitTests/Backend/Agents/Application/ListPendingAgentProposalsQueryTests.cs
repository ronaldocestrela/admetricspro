using Agents.Application.Abstractions;
using Agents.Application.Proposals.DTOs;
using Agents.Application.Proposals.Queries.ListPendingAgentProposals;
using Agents.Domain;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;
using FluentAssertions;
using Xunit;

namespace UnitTests.Backend.Agents.Application;

/// <summary>
/// Testes da consulta <see cref="ListPendingAgentProposalsQueryHandler"/> (Subfase 7.1).
/// </summary>
public sealed class ListPendingAgentProposalsQueryTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly Guid OtherWorkspaceId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
    private static readonly Guid UserId = Guid.Parse("11111111-2222-3333-4444-555555555555");

    /// <summary>
    /// A consulta exige agents.read no workspace informado.
    /// </summary>
    [Fact]
    public void Query_DeveExigirPermissaoAgentsRead()
    {
        var attribute = typeof(ListPendingAgentProposalsQuery)
            .GetCustomAttributes(typeof(RequireTenantPermissionAttribute), inherit: true)
            .Cast<RequireTenantPermissionAttribute>()
            .Single();

        attribute.Permission.Should().Be(TenantPermission.AgentsRead);
        attribute.WorkspaceIdProperty.Should().Be(nameof(ListPendingAgentProposalsQuery.WorkspaceId));
    }

    /// <summary>
    /// Workspace vazio não consulta o repositório.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoWorkspaceVazio_DeveFalharSemRepositorio()
    {
        var proposals = new InMemoryAgentProposalRepository();
        var handler = new ListPendingAgentProposalsQueryHandler(proposals);

        var result = await handler.Handle(new ListPendingAgentProposalsQuery(Guid.Empty), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
        proposals.ListCalls.Should().Be(0);
    }

    /// <summary>
    /// Workspace sem pendente devolve lista vazia.
    /// </summary>
    [Fact]
    public async Task Handle_SemPendentes_DeveDevolverListaVazia()
    {
        var approved = AgentProposal.Create(WorkspaceId, AgentKind.Seo, Guid.NewGuid(), """{"schema":"agents.fake.v1"}""").Value;
        approved.Approve(UserId, DateTime.UtcNow, null).IsSuccess.Should().BeTrue();
        var proposals = new InMemoryAgentProposalRepository();
        proposals.Seed(approved);
        var handler = new ListPendingAgentProposalsQueryHandler(proposals);

        var result = await handler.Handle(new ListPendingAgentProposalsQuery(WorkspaceId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
    }

    /// <summary>
    /// Lista só pendentes do workspace, versão maior primeiro, com o JSON do gate.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoHaPendentes_DeveOrdenarVersaoDescEIsolarWorkspace()
    {
        var first = AgentProposal.Create(WorkspaceId, AgentKind.Seo, Guid.NewGuid(), """{"v":1}""").Value;
        var successor = first.Supersede("""{"v":2}""").Value;
        var geo = AgentProposal.Create(WorkspaceId, AgentKind.Geo, Guid.NewGuid(), """{"geo":true}""").Value;
        var approved = AgentProposal.Create(WorkspaceId, AgentKind.Strategist, Guid.NewGuid(), """{"ok":true}""").Value;
        approved.Approve(UserId, DateTime.UtcNow, "segue").IsSuccess.Should().BeTrue();
        var other = AgentProposal.Create(OtherWorkspaceId, AgentKind.Seo, Guid.NewGuid(), """{"other":true}""").Value;

        var proposals = new InMemoryAgentProposalRepository();
        proposals.Seed(first, successor, geo, approved, other);
        var handler = new ListPendingAgentProposalsQueryHandler(proposals);

        var result = await handler.Handle(new ListPendingAgentProposalsQuery(WorkspaceId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(2);
        result.Value.Select(item => item.ProposalId).Should().Equal(successor.Id, geo.Id);
        result.Value[0].Version.Should().Be(2);
        result.Value[0].Status.Should().Be(ProposalStatus.PendingApproval);
        result.Value[0].PayloadJson.Should().Be("""{"v":2}""");
        result.Value[0].AgentKind.Should().Be(AgentKind.Seo);
        result.Value[0].RunId.Should().Be(successor.RunId);
        result.Value[0].WorkspaceId.Should().Be(WorkspaceId);
        result.Value.Should().NotContain(item => item.ProposalId == first.Id);
        result.Value.Should().NotContain(item => item.ProposalId == approved.Id);
        result.Value.Should().NotContain(item => item.ProposalId == other.Id);
        AssertDtoHasNoPromptFields();
    }

    /// <summary>
    /// O DTO da pendente inclui o JSON do gate e omite prompt e decisão.
    /// </summary>
    [Fact]
    public void Dto_DeveExporPayloadSemPromptNemDecisao()
    {
        AssertDtoHasNoPromptFields();
        typeof(PendingAgentProposalDto).GetProperties().Select(property => property.Name)
            .Should().Contain("PayloadJson");
    }

    private static void AssertDtoHasNoPromptFields()
    {
        var names = typeof(PendingAgentProposalDto).GetProperties().Select(property => property.Name).ToArray();
        names.Should().NotContain(["Prompt", "RawResponse", "ModelResponse", "DecidedByUserId", "Comment"]);
    }

    private sealed class InMemoryAgentProposalRepository : IAgentProposalRepository
    {
        private readonly List<AgentProposal> _items = [];

        public int ListCalls { get; private set; }

        public void Seed(params AgentProposal[] proposals) => _items.AddRange(proposals);

        /// <inheritdoc />
        public Task<AgentProposal?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.FirstOrDefault(proposal => proposal.Id == id));

        /// <inheritdoc />
        public Task<AgentProposal?> GetByRunIdAsync(Guid runId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.Where(proposal => proposal.RunId == runId).OrderByDescending(proposal => proposal.Version).FirstOrDefault());

        /// <inheritdoc />
        public Task AddAsync(AgentProposal proposal, CancellationToken cancellationToken = default) => Task.CompletedTask;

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
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AgentProposal>>([]);

        /// <inheritdoc />
        public Task<AgentProposal?> GetCurrentApprovedByWorkspaceAndKindAsync(
            Guid workspaceId,
            AgentKind kind,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<AgentProposal?>(null);

        /// <inheritdoc />
        public Task<IReadOnlyList<AgentProposal>> ListPendingByWorkspaceAsync(
            Guid workspaceId,
            CancellationToken cancellationToken = default)
        {
            ListCalls++;
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<AgentProposal> pending = _items
                .Where(proposal =>
                    proposal.WorkspaceId == workspaceId
                    && proposal.Status == ProposalStatus.PendingApproval)
                .ToList();
            return Task.FromResult(pending);
        }
    }
}
