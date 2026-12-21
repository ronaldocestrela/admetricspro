using Agents.Application.Abstractions;
using Agents.Application.Proposals;
using Agents.Application.Runs;
using Agents.Application.Runs.Commands.ExecuteAgentRun;
using Agents.Domain;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace UnitTests.Backend.Agents.Application;

/// <summary>
/// Testes do comando que executa a corrida e materializa a proposta (Subfases 3.2.2 e 4.1).
/// </summary>
public sealed class ExecuteAgentRunCommandTests
{
    private const string MinimumPayload = FakeAgentRunExecutor.MinimumPayloadJson;

    private readonly InMemoryAgentRunRepository _runs = new();
    private readonly InMemoryAgentProposalRepository _proposals = new();
    private readonly IAgentsUnitOfWork _unitOfWork = Substitute.For<IAgentsUnitOfWork>();
    private readonly IAgentRunExecutor _executor = Substitute.For<IAgentRunExecutor>();
    private readonly IProposalGateRegistry _gates = ProposalGateRegistry.CreateDefault();

    /// <summary>
    /// Inicializa o executor falso com o JSON mínimo aceito.
    /// </summary>
    public ExecuteAgentRunCommandTests()
    {
        _unitOfWork.CommitAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(1));
        _executor.ExecuteAsync(Arg.Any<AgentRun>(), Arg.Any<CancellationToken>())
            .Returns(Result<string>.Success(MinimumPayload));
    }

    /// <summary>
    /// Corrida inexistente devolve Agents.RunNotFound sem commit.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoCorridaAusente_DeveRetornarRunNotFound()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(new ExecuteAgentRunCommand(Guid.NewGuid()), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.RunNotFound.Code);
        result.Error.Type.Should().Be(ErrorType.NotFound);
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
        await _executor.DidNotReceive().ExecuteAsync(Arg.Any<AgentRun>(), Arg.Any<CancellationToken>());
        _proposals.Items.Should().BeEmpty();
    }

    /// <summary>
    /// Corrida enfileirada com payload mínimo termina Succeeded e grava proposta pendente versão 1.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoQueuedComPayloadMinimo_DeveMarcarSucceededEGravarProposta()
    {
        var run = await SeedAsync(AgentRunStatus.Queued);
        var handler = CreateHandler();

        var result = await handler.Handle(new ExecuteAgentRunCommand(run.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        run.Status.Should().Be(AgentRunStatus.Succeeded);
        await _executor.Received(1).ExecuteAsync(run, Arg.Any<CancellationToken>());
        await _unitOfWork.Received().CommitAsync(Arg.Any<CancellationToken>());
        _proposals.Items.Should().ContainSingle();
        var proposal = _proposals.Items[0];
        proposal.RunId.Should().Be(run.Id);
        proposal.WorkspaceId.Should().Be(run.WorkspaceId);
        proposal.Kind.Should().Be(run.Kind);
        proposal.Version.Should().Be(1);
        proposal.Status.Should().Be(ProposalStatus.PendingApproval);
        proposal.PayloadJson.Should().Be(MinimumPayload);
    }

    /// <summary>
    /// Payload vazio completa a corrida como Failed com Agents.ProposalInvalid e não grava proposta.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoPayloadVazio_DeveFalharSemGravarProposta()
    {
        var run = await SeedAsync(AgentRunStatus.Queued);
        _executor.ExecuteAsync(Arg.Any<AgentRun>(), Arg.Any<CancellationToken>())
            .Returns(Result<string>.Success(string.Empty));
        var handler = CreateHandler();

        var result = await handler.Handle(new ExecuteAgentRunCommand(run.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.ProposalInvalid.Code);
        run.Status.Should().Be(AgentRunStatus.Failed);
        run.FailureCode.Should().Be(AgentsErrors.ProposalInvalid.Code);
        _proposals.Items.Should().BeEmpty();
    }

    /// <summary>
    /// Kind sem gate completa a corrida como Failed com Agents.ProposalInvalid e não grava proposta.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoKindSemGate_DeveFalharSemGravarProposta()
    {
        var run = await SeedAsync(AgentRunStatus.Queued);
        var handler = CreateHandler(new ProposalGateRegistry(new Dictionary<AgentKind, IProposalGate>()));

        var result = await handler.Handle(new ExecuteAgentRunCommand(run.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.ProposalInvalid.Code);
        run.Status.Should().Be(AgentRunStatus.Failed);
        run.FailureCode.Should().Be(AgentsErrors.ProposalInvalid.Code);
        _proposals.Items.Should().BeEmpty();
    }

    /// <summary>
    /// Segunda execução em Succeeded é idempotente e não chama o executor de novo nem duplica proposta.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoJaSucceeded_DeveSerIdempotente()
    {
        var run = await SeedAsync(AgentRunStatus.Succeeded);
        var existing = AgentProposal.Create(run.WorkspaceId, run.Kind, run.Id, MinimumPayload).Value;
        await _proposals.AddAsync(existing, CancellationToken.None);
        var handler = CreateHandler();

        var result = await handler.Handle(new ExecuteAgentRunCommand(run.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        run.Status.Should().Be(AgentRunStatus.Succeeded);
        await _executor.DidNotReceive().ExecuteAsync(Arg.Any<AgentRun>(), Arg.Any<CancellationToken>());
        _proposals.Items.Should().ContainSingle();
    }

    /// <summary>
    /// Corrida já Failed não reabre a mesma linha.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoJaFailed_NaoDeveReabrirALinha()
    {
        var run = await SeedAsync(AgentRunStatus.Failed);
        var handler = CreateHandler();

        var result = await handler.Handle(new ExecuteAgentRunCommand(run.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        run.Status.Should().Be(AgentRunStatus.Failed);
        run.FailureCode.Should().Be("Agents.ProposalInvalid");
        await _executor.DidNotReceive().ExecuteAsync(Arg.Any<AgentRun>(), Arg.Any<CancellationToken>());
        _proposals.Items.Should().BeEmpty();
    }

    /// <summary>
    /// Falha de negócio do executor marca a corrida Failed com o código estável e não grava proposta.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoExecutorFalha_DeveMarcarFailed()
    {
        var run = await SeedAsync(AgentRunStatus.Queued);
        _executor.ExecuteAsync(Arg.Any<AgentRun>(), Arg.Any<CancellationToken>())
            .Returns(Result<string>.Failure(Error.Failure("Agents.ProposalInvalid", "Payload vazio.")));
        var handler = CreateHandler();

        var result = await handler.Handle(new ExecuteAgentRunCommand(run.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Agents.ProposalInvalid");
        run.Status.Should().Be(AgentRunStatus.Failed);
        run.FailureCode.Should().Be("Agents.ProposalInvalid");
        _proposals.Items.Should().BeEmpty();
    }

    /// <summary>
    /// Falha transitória não conclui a corrida, para o consumidor reagendar a outbox.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoFalhaTransitoria_NaoDeveMarcarFailed()
    {
        var run = await SeedAsync(AgentRunStatus.Queued);
        _executor.ExecuteAsync(Arg.Any<AgentRun>(), Arg.Any<CancellationToken>())
            .Returns(Result<string>.Failure(new TransientRunFailure()));
        var handler = CreateHandler();

        var result = await handler.Handle(new ExecuteAgentRunCommand(run.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().BeAssignableTo<ITransientIntegrationFailure>();
        run.Status.Should().Be(AgentRunStatus.Running);
        _proposals.Items.Should().BeEmpty();
    }

    /// <summary>
    /// Retry de corrida Running que já tem proposta daquele runId só completa a corrida.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoRunningJaTemProposta_NaoDeveDuplicar()
    {
        var run = await SeedAsync(AgentRunStatus.Running);
        var existing = AgentProposal.Create(run.WorkspaceId, run.Kind, run.Id, MinimumPayload).Value;
        await _proposals.AddAsync(existing, CancellationToken.None);
        var handler = CreateHandler();

        var result = await handler.Handle(new ExecuteAgentRunCommand(run.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        run.Status.Should().Be(AgentRunStatus.Succeeded);
        _proposals.Items.Should().ContainSingle().Which.Id.Should().Be(existing.Id);
    }

    private ExecuteAgentRunCommandHandler CreateHandler(IProposalGateRegistry? gates = null) =>
        new(_runs, _proposals, _unitOfWork, _executor, gates ?? _gates);

    private async Task<AgentRun> SeedAsync(AgentRunStatus status)
    {
        var queued = AgentRun.Queue(Guid.NewGuid(), AgentKind.Seo, "execute-key", Guid.NewGuid());
        queued.IsSuccess.Should().BeTrue();
        var run = queued.Value;
        if (status is AgentRunStatus.Running or AgentRunStatus.Succeeded or AgentRunStatus.Failed)
        {
            run.MarkRunning().IsSuccess.Should().BeTrue();
        }

        if (status == AgentRunStatus.Succeeded)
        {
            run.Complete().IsSuccess.Should().BeTrue();
        }

        if (status == AgentRunStatus.Failed)
        {
            run.Fail(Error.Failure("Agents.ProposalInvalid", "O payload da proposta veio vazio.")).IsSuccess.Should().BeTrue();
        }

        await _runs.AddAsync(run, CancellationToken.None);
        return run;
    }

    private sealed record TransientRunFailure()
        : Error("Agents.Transient", "Falha transitória de teste.", ErrorType.Failure), ITransientIntegrationFailure
    {
        /// <inheritdoc />
        public DateTimeOffset? NextAttemptAtUtc => DateTimeOffset.UtcNow.AddMinutes(1);
    }

    private sealed class InMemoryAgentRunRepository : IAgentRunRepository
    {
        private readonly List<AgentRun> _items = [];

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
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult<AgentRun?>(null);
        }

        /// <inheritdoc />
        public Task AddAsync(AgentRun run, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _items.Add(run);
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task UpdateAsync(AgentRun run, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task<int> CountByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_items.Count(run => run.WorkspaceId == workspaceId));
        }
    }

    private sealed class InMemoryAgentProposalRepository : IAgentProposalRepository
    {
        public List<AgentProposal> Items { get; } = [];

        /// <inheritdoc />
        public Task<AgentProposal?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(Items.FirstOrDefault(proposal => proposal.Id == id));
        }

        /// <inheritdoc />
        public Task<AgentProposal?> GetByRunIdAsync(Guid runId, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(Items
                .Where(proposal => proposal.RunId == runId)
                .OrderByDescending(proposal => proposal.Version)
                .FirstOrDefault());
        }

        /// <inheritdoc />
        public Task AddAsync(AgentProposal proposal, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Items.Add(proposal);
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task UpdateAsync(AgentProposal proposal, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task<int> CountByWorkspaceAndStatusAsync(
            Guid workspaceId,
            ProposalStatus status,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(Items.Count(proposal =>
                proposal.WorkspaceId == workspaceId && proposal.Status == status));
        }

        /// <inheritdoc />
        public Task<IReadOnlyList<AgentProposal>> ListApprovedByWorkspaceAndKindAsync(
            Guid workspaceId,
            AgentKind kind,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<AgentProposal> approved = Items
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
                Items.Where(proposal => proposal.WorkspaceId == workspaceId && proposal.Kind == kind));
            return Task.FromResult(current.IsSuccess ? current.Value : null);
        }
    }
}
