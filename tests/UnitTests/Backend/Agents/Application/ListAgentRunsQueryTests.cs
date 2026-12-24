using Agents.Application.Abstractions;
using Agents.Application.Runs.DTOs;
using Agents.Application.Runs.Queries.ListAgentRuns;
using Agents.Domain;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;
using FluentAssertions;
using Xunit;

namespace UnitTests.Backend.Agents.Application;

/// <summary>
/// Testes da consulta <see cref="ListAgentRunsQueryHandler"/> (Subfase 7.1).
/// </summary>
public sealed class ListAgentRunsQueryTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly Guid OtherWorkspaceId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
    private const string InputHash = "abc123";

    /// <summary>
    /// A consulta exige agents.read no workspace informado.
    /// </summary>
    [Fact]
    public void Query_DeveExigirPermissaoAgentsRead()
    {
        var attribute = typeof(ListAgentRunsQuery)
            .GetCustomAttributes(typeof(RequireTenantPermissionAttribute), inherit: true)
            .Cast<RequireTenantPermissionAttribute>()
            .Single();

        attribute.Permission.Should().Be(TenantPermission.AgentsRead);
        attribute.WorkspaceIdProperty.Should().Be(nameof(ListAgentRunsQuery.WorkspaceId));
    }

    /// <summary>
    /// Workspace vazio não consulta o repositório.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoWorkspaceVazio_DeveFalharSemRepositorio()
    {
        var runs = new InMemoryAgentRunRepository();
        var proposals = new InMemoryAgentProposalRepository();
        var handler = new ListAgentRunsQueryHandler(runs, proposals);

        var result = await handler.Handle(new ListAgentRunsQuery(Guid.Empty), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
        runs.ListCalls.Should().Be(0);
        proposals.GetByRunIdCalls.Should().Be(0);
    }

    /// <summary>
    /// Workspace sem corridas devolve lista vazia.
    /// </summary>
    [Fact]
    public async Task Handle_SemLinhas_DeveDevolverListaVazia()
    {
        var handler = new ListAgentRunsQueryHandler(
            new InMemoryAgentRunRepository(),
            new InMemoryAgentProposalRepository());

        var result = await handler.Handle(new ListAgentRunsQuery(WorkspaceId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
    }

    /// <summary>
    /// Lista só o workspace pedido, da corrida mais recente para a mais antiga.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoHaCorridas_DeveOrdenarMaisRecentePrimeiroEIsolarWorkspace()
    {
        var older = QueueRun(WorkspaceId, "older");
        await Task.Delay(20);
        var newer = QueueRun(WorkspaceId, "newer");
        newer.MarkRunning().IsSuccess.Should().BeTrue();
        newer.Complete().IsSuccess.Should().BeTrue();
        var other = QueueRun(OtherWorkspaceId, "other");
        var proposal = AgentProposal.Create(WorkspaceId, AgentKind.Seo, newer.Id, """{"schema":"agents.fake.v1"}""").Value;

        var runs = new InMemoryAgentRunRepository();
        runs.Seed(older, newer, other);
        var proposals = new InMemoryAgentProposalRepository();
        proposals.Seed(proposal);
        var handler = new ListAgentRunsQueryHandler(runs, proposals);

        var result = await handler.Handle(new ListAgentRunsQuery(WorkspaceId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(2);
        result.Value.Select(item => item.RunId).Should().Equal(newer.Id, older.Id);
        result.Value[0].Status.Should().Be(AgentRunStatus.Succeeded);
        result.Value[0].ProposalId.Should().Be(proposal.Id);
        result.Value[0].InputHash.Should().Be("newer");
        result.Value[1].Status.Should().Be(AgentRunStatus.Queued);
        result.Value[1].ProposalId.Should().BeNull();
        result.Value.Should().OnlyContain(item => item.WorkspaceId == WorkspaceId);
        AssertDtoHasNoPayloadFields();
    }

    /// <summary>
    /// Corrida falha entra na lista com o código estável.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoFailed_DeveDevolverCodigoDeErroEstavel()
    {
        var run = QueueRun(WorkspaceId, InputHash);
        run.MarkRunning().IsSuccess.Should().BeTrue();
        run.Fail(AgentsErrors.ProposalInvalid).IsSuccess.Should().BeTrue();
        var runs = new InMemoryAgentRunRepository();
        runs.Seed(run);
        var handler = new ListAgentRunsQueryHandler(runs, new InMemoryAgentProposalRepository());

        var result = await handler.Handle(new ListAgentRunsQuery(WorkspaceId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle();
        result.Value[0].Status.Should().Be(AgentRunStatus.Failed);
        result.Value[0].FailureCode.Should().Be(AgentsErrors.ProposalInvalid.Code);
        result.Value[0].FailureDescription.Should().Be(AgentsErrors.ProposalInvalid.Description);
    }

    private static AgentRun QueueRun(Guid workspaceId, string inputHash)
    {
        var key = AgentRunIdempotencyKey.Create(workspaceId, AgentKind.Seo, inputHash).Value;
        return AgentRun.Queue(workspaceId, AgentKind.Seo, key, Guid.NewGuid()).Value;
    }

    private static void AssertDtoHasNoPayloadFields()
    {
        var names = typeof(AgentRunDto).GetProperties().Select(property => property.Name).ToArray();
        names.Should().NotContain(["PayloadJson", "Payload", "Prompt", "RawResponse", "ModelResponse"]);
    }

    private sealed class InMemoryAgentRunRepository : IAgentRunRepository
    {
        private readonly List<AgentRun> _items = [];

        public int ListCalls { get; private set; }

        public void Seed(params AgentRun[] runs) => _items.AddRange(runs);

        /// <inheritdoc />
        public Task<AgentRun?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_items.FirstOrDefault(run => run.Id == id));
        }

        /// <inheritdoc />
        public Task<AgentRun?> GetLatestByIdempotencyKeyAsync(
            Guid workspaceId,
            AgentKind kind,
            string idempotencyKey,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<AgentRun?>(null);

        /// <inheritdoc />
        public Task AddAsync(AgentRun run, CancellationToken cancellationToken = default) => Task.CompletedTask;

        /// <inheritdoc />
        public Task UpdateAsync(AgentRun run, CancellationToken cancellationToken = default) => Task.CompletedTask;

        /// <inheritdoc />
        public Task<int> CountByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.Count(run => run.WorkspaceId == workspaceId));

        /// <inheritdoc />
        public Task<IReadOnlyList<AgentRun>> ListByWorkspaceAsync(
            Guid workspaceId,
            CancellationToken cancellationToken = default)
        {
            ListCalls++;
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<AgentRun> listed = _items.Where(run => run.WorkspaceId == workspaceId).ToList();
            return Task.FromResult(listed);
        }
    }

    private sealed class InMemoryAgentProposalRepository : IAgentProposalRepository
    {
        private readonly List<AgentProposal> _items = [];

        public int GetByRunIdCalls { get; private set; }

        public void Seed(params AgentProposal[] proposals) => _items.AddRange(proposals);

        /// <inheritdoc />
        public Task<AgentProposal?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.FirstOrDefault(proposal => proposal.Id == id));

        /// <inheritdoc />
        public Task<AgentProposal?> GetByRunIdAsync(Guid runId, CancellationToken cancellationToken = default)
        {
            GetByRunIdCalls++;
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_items
                .Where(proposal => proposal.RunId == runId)
                .OrderByDescending(proposal => proposal.Version)
                .FirstOrDefault());
        }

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
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AgentProposal>>([]);
    }
}
