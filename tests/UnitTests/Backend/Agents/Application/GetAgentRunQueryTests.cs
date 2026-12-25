using Agents.Application.Abstractions;
using Agents.Application.Runs.DTOs;
using Agents.Application.Runs.Queries.GetAgentRun;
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
/// Testes da consulta <see cref="GetAgentRunQueryHandler"/> (Subfase 3.3).
/// </summary>
public sealed class GetAgentRunQueryTests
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
        var attribute = typeof(GetAgentRunQuery)
            .GetCustomAttributes(typeof(RequireTenantPermissionAttribute), inherit: true)
            .Cast<RequireTenantPermissionAttribute>()
            .Single();

        attribute.Permission.Should().Be(TenantPermission.AgentsRead);
        attribute.WorkspaceIdProperty.Should().Be(nameof(GetAgentRunQuery.WorkspaceId));
    }

    /// <summary>
    /// Workspace vazio não consulta o repositório.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoWorkspaceVazio_DeveFalharSemRepositorio()
    {
        var runs = new InMemoryAgentRunRepository();
        var proposals = new InMemoryAgentProposalRepository();
        var handler = new GetAgentRunQueryHandler(runs, proposals);

        var result = await handler.Handle(new GetAgentRunQuery(Guid.NewGuid(), Guid.Empty), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
        runs.GetByIdCalls.Should().Be(0);
        proposals.GetByRunIdCalls.Should().Be(0);
    }

    /// <summary>
    /// Corrida inexistente devolve Agents.RunNotFound.
    /// </summary>
    [Fact]
    public async Task Handle_SemLinha_DeveRetornarRunNotFound()
    {
        var handler = new GetAgentRunQueryHandler(new InMemoryAgentRunRepository(), new InMemoryAgentProposalRepository());

        var result = await handler.Handle(new GetAgentRunQuery(Guid.NewGuid(), WorkspaceId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.RunNotFound.Code);
        result.Error.Type.Should().Be(ErrorType.NotFound);
    }

    /// <summary>
    /// Corrida de outro workspace devolve Agents.RunNotFound e não vaza a existência.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoCorridaDeOutroWorkspace_DeveRetornarRunNotFound()
    {
        var run = QueueRun(OtherWorkspaceId);
        var runs = new InMemoryAgentRunRepository();
        runs.Seed(run);
        var proposals = new InMemoryAgentProposalRepository();
        var handler = new GetAgentRunQueryHandler(runs, proposals);

        var result = await handler.Handle(new GetAgentRunQuery(run.Id, WorkspaceId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.RunNotFound.Code);
        proposals.GetByRunIdCalls.Should().Be(0);
    }

    /// <summary>
    /// Corrida enfileirada devolve status, tentativa e referências de entrada, sem proposta.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoQueued_DeveDevolverSnapshotSemProposta()
    {
        var run = QueueRun(WorkspaceId);
        var runs = new InMemoryAgentRunRepository();
        runs.Seed(run);
        var handler = new GetAgentRunQueryHandler(runs, new InMemoryAgentProposalRepository());

        var result = await handler.Handle(new GetAgentRunQuery(run.Id, WorkspaceId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        AssertSnapshot(result.Value, run, AgentRunStatus.Queued, proposalId: null);
        result.Value.FailureCode.Should().BeNull();
        result.Value.FailureDescription.Should().BeNull();
    }

    /// <summary>
    /// Corrida bem-sucedida devolve o identificador da proposta, sem o JSON.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoSucceeded_DeveDevolverProposalIdSemPayload()
    {
        var run = QueueRun(WorkspaceId);
        run.MarkRunning().IsSuccess.Should().BeTrue();
        run.Complete().IsSuccess.Should().BeTrue();
        var proposal = AgentProposal.Create(WorkspaceId, AgentKind.Seo, run.Id, """{"schema":"agents.fake.v1"}""").Value;
        var runs = new InMemoryAgentRunRepository();
        runs.Seed(run);
        var proposals = new InMemoryAgentProposalRepository();
        proposals.Seed(proposal);
        var handler = new GetAgentRunQueryHandler(runs, proposals);

        var result = await handler.Handle(new GetAgentRunQuery(run.Id, WorkspaceId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        AssertSnapshot(result.Value, run, AgentRunStatus.Succeeded, proposal.Id);
        result.Value.FailureCode.Should().BeNull();
        AssertDtoHasNoPayloadFields();
    }

    /// <summary>
    /// Corrida falha devolve o código estável e a descrição, sem proposta.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoFailed_DeveDevolverCodigoDeErroEstavel()
    {
        var run = QueueRun(WorkspaceId);
        run.MarkRunning().IsSuccess.Should().BeTrue();
        run.Fail(AgentsErrors.ProposalInvalid).IsSuccess.Should().BeTrue();
        var runs = new InMemoryAgentRunRepository();
        runs.Seed(run);
        var handler = new GetAgentRunQueryHandler(runs, new InMemoryAgentProposalRepository());

        var result = await handler.Handle(new GetAgentRunQuery(run.Id, WorkspaceId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        AssertSnapshot(result.Value, run, AgentRunStatus.Failed, proposalId: null);
        result.Value.FailureCode.Should().Be(AgentsErrors.ProposalInvalid.Code);
        result.Value.FailureDescription.Should().Be(AgentsErrors.ProposalInvalid.Description);
    }

    /// <summary>
    /// O DTO público não declara prompt, payload nem resposta crua do modelo.
    /// </summary>
    [Fact]
    public void Dto_NaoDeveExporPromptNemPayload()
    {
        AssertDtoHasNoPayloadFields();
    }

    private static AgentRun QueueRun(Guid workspaceId)
    {
        var key = AgentRunIdempotencyKey.Create(workspaceId, AgentKind.Seo, InputHash).Value;
        return AgentRun.Queue(workspaceId, AgentKind.Seo, key, Guid.Parse("9b1deb4d-3b7d-4bad-9bdd-2b0d7b3dcb6d")).Value;
    }

    private static void AssertSnapshot(AgentRunDto dto, AgentRun run, AgentRunStatus status, Guid? proposalId)
    {
        dto.RunId.Should().Be(run.Id);
        dto.WorkspaceId.Should().Be(run.WorkspaceId);
        dto.AgentKind.Should().Be(run.Kind);
        dto.Status.Should().Be(status);
        dto.Attempt.Should().Be(run.Attempt);
        dto.InputHash.Should().Be(InputHash);
        dto.IdempotencyKey.Should().Be(run.IdempotencyKey);
        dto.CorrelationId.Should().Be(run.CorrelationId);
        dto.QueuedAtUtc.Should().Be(run.QueuedAtUtc);
        dto.ProposalId.Should().Be(proposalId);
    }

    private static void AssertDtoHasNoPayloadFields()
    {
        var names = typeof(AgentRunDto).GetProperties().Select(property => property.Name).ToArray();
        names.Should().NotContain(["PayloadJson", "Payload", "Prompt", "RawResponse", "ModelResponse"]);
    }

    private sealed class InMemoryAgentRunRepository : IAgentRunRepository
    {
        private readonly List<AgentRun> _items = [];

        public int GetByIdCalls { get; private set; }

        public void Seed(params AgentRun[] runs) => _items.AddRange(runs);

        /// <inheritdoc />
        public Task<AgentRun?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            GetByIdCalls++;
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_items.FirstOrDefault(run => run.Id == id));
        }

        /// <inheritdoc />
        public Task<AgentRun?> GetLatestByIdempotencyKeyAsync(
            Guid workspaceId,
            AgentKind kind,
            string idempotencyKey,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult<AgentRun?>(null);
        }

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
        public Task<AgentProposal?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_items.FirstOrDefault(proposal => proposal.Id == id));
        }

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
}
