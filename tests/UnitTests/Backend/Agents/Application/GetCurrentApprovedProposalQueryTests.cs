using Agents.Application.Abstractions;
using Agents.Application.Proposals.DTOs;
using Agents.Application.Proposals.Queries.GetCurrentApprovedProposal;
using Agents.Domain;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Primitives;
using BuildingBlocks.Domain.Tenants;
using FluentAssertions;
using Xunit;

namespace UnitTests.Backend.Agents.Application;

/// <summary>
/// Testes da consulta <see cref="GetCurrentApprovedProposalQueryHandler"/> (Subfase 4.3).
/// </summary>
public sealed class GetCurrentApprovedProposalQueryTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly Guid OtherWorkspaceId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
    private static readonly Guid UserId = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private static readonly DateTime DecidedAtUtc = new(2026, 12, 21, 18, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// A consulta exige agents.read no workspace informado.
    /// </summary>
    [Fact]
    public void Query_DeveExigirPermissaoAgentsRead()
    {
        var attribute = typeof(GetCurrentApprovedProposalQuery)
            .GetCustomAttributes(typeof(RequireTenantPermissionAttribute), inherit: true)
            .Cast<RequireTenantPermissionAttribute>()
            .Single();

        attribute.Permission.Should().Be(TenantPermission.AgentsRead);
        attribute.WorkspaceIdProperty.Should().Be(nameof(GetCurrentApprovedProposalQuery.WorkspaceId));
    }

    /// <summary>
    /// Workspace vazio não consulta o repositório.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoWorkspaceVazio_DeveFalharSemRepositorio()
    {
        var proposals = new InMemoryAgentProposalRepository();
        var handler = new GetCurrentApprovedProposalQueryHandler(proposals);

        var result = await handler.Handle(
            new GetCurrentApprovedProposalQuery(Guid.Empty, AgentKind.Seo),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
        proposals.GetCurrentCalls.Should().Be(0);
    }

    /// <summary>
    /// Sem proposta aprovada devolve Agents.ProposalNotFound.
    /// </summary>
    [Fact]
    public async Task Handle_SemAprovada_DeveRetornarProposalNotFound()
    {
        var pending = AgentProposal.Create(WorkspaceId, AgentKind.Seo, Guid.NewGuid(), """{"schema":"agents.fake.v1"}""").Value;
        var proposals = new InMemoryAgentProposalRepository();
        proposals.Seed(pending);
        var handler = new GetCurrentApprovedProposalQueryHandler(proposals);

        var result = await handler.Handle(
            new GetCurrentApprovedProposalQuery(WorkspaceId, AgentKind.Seo),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.ProposalNotFound.Code);
        result.Error.Type.Should().Be(ErrorType.NotFound);
    }

    /// <summary>
    /// A vigente devolve o documento aceito pelo gate, sem prompt.
    /// </summary>
    [Fact]
    public async Task Handle_ComAprovada_DeveDevolverVigenteComPayload()
    {
        var approved = SeedApproved(WorkspaceId, AgentKind.Seo, """{"schema":"agents.fake.v1"}""");
        var proposals = new InMemoryAgentProposalRepository();
        proposals.Seed(approved);
        var handler = new GetCurrentApprovedProposalQueryHandler(proposals);

        var result = await handler.Handle(
            new GetCurrentApprovedProposalQuery(WorkspaceId, AgentKind.Seo),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ProposalId.Should().Be(approved.Id);
        result.Value.WorkspaceId.Should().Be(WorkspaceId);
        result.Value.AgentKind.Should().Be(AgentKind.Seo);
        result.Value.RunId.Should().Be(approved.RunId);
        result.Value.Version.Should().Be(1);
        result.Value.Status.Should().Be(ProposalStatus.Approved);
        result.Value.PayloadJson.Should().Be("""{"schema":"agents.fake.v1"}""");
        result.Value.DecidedByUserId.Should().Be(UserId);
        result.Value.DecidedAtUtc.Should().Be(DecidedAtUtc);
        result.Value.Comment.Should().Be("ok");
        AssertDtoHasNoPromptFields();
    }

    /// <summary>
    /// A vigente de outro kind ou de outro workspace não é devolvida.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoKindOuWorkspaceDiferente_DeveRetornarProposalNotFound()
    {
        var geo = SeedApproved(WorkspaceId, AgentKind.Geo, """{"geo":true}""");
        var other = SeedApproved(OtherWorkspaceId, AgentKind.Seo, """{"other":true}""");
        var proposals = new InMemoryAgentProposalRepository();
        proposals.Seed(geo, other);
        var handler = new GetCurrentApprovedProposalQueryHandler(proposals);

        var result = await handler.Handle(
            new GetCurrentApprovedProposalQuery(WorkspaceId, AgentKind.Seo),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.ProposalNotFound.Code);
    }

    /// <summary>
    /// Com duas aprovadas legado a leitura devolve a de maior versão.
    /// </summary>
    [Fact]
    public async Task Handle_ComDuasAprovadas_DeveDevolverMaiorVersao()
    {
        var older = SeedApproved(WorkspaceId, AgentKind.Seo, """{"v":1}""");
        var lineage = AgentProposal.Create(WorkspaceId, AgentKind.Seo, Guid.NewGuid(), """{"v":1}""").Value;
        var newer = lineage.Supersede("""{"v":2}""").Value;
        newer.Approve(UserId, DecidedAtUtc, "maior").IsSuccess.Should().BeTrue();
        var proposals = new InMemoryAgentProposalRepository();
        proposals.Seed(older, newer);
        var handler = new GetCurrentApprovedProposalQueryHandler(proposals);

        var result = await handler.Handle(
            new GetCurrentApprovedProposalQuery(WorkspaceId, AgentKind.Seo),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ProposalId.Should().Be(newer.Id);
        result.Value.Version.Should().Be(2);
        result.Value.PayloadJson.Should().Be("""{"v":2}""");
    }

    private static AgentProposal SeedApproved(Guid workspaceId, AgentKind kind, string payload)
    {
        var proposal = AgentProposal.Create(workspaceId, kind, Guid.NewGuid(), payload).Value;
        proposal.Approve(UserId, DecidedAtUtc, "ok").IsSuccess.Should().BeTrue();
        return proposal;
    }

    private static void AssertDtoHasNoPromptFields()
    {
        var names = typeof(CurrentApprovedProposalDto).GetProperties().Select(property => property.Name).ToArray();
        names.Should().Contain("PayloadJson");
        names.Should().NotContain(["Prompt", "RawResponse", "ModelResponse"]);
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
