using Agents.Application.Abstractions;
using Agents.Application.Runs.Commands.ExecuteAgentRun;
using Agents.Domain;
using Agents.Domain.Runs;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace UnitTests.Backend.Agents.Application;

/// <summary>
/// Testes do comando que executa a corrida do agente falso (Subfase 3.2.2).
/// </summary>
public sealed class ExecuteAgentRunCommandTests
{
    private readonly InMemoryAgentRunRepository _runs = new();
    private readonly IAgentsUnitOfWork _unitOfWork = Substitute.For<IAgentsUnitOfWork>();
    private readonly IAgentRunExecutor _executor = Substitute.For<IAgentRunExecutor>();

    /// <summary>
    /// Inicializa o executor falso com sucesso.
    /// </summary>
    public ExecuteAgentRunCommandTests()
    {
        _unitOfWork.CommitAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(1));
        _executor.ExecuteAsync(Arg.Any<AgentRun>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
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
    }

    /// <summary>
    /// Corrida enfileirada passa por Running e termina Succeeded.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoQueued_DeveMarcarSucceeded()
    {
        var run = await SeedAsync(AgentRunStatus.Queued);
        var handler = CreateHandler();

        var result = await handler.Handle(new ExecuteAgentRunCommand(run.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        run.Status.Should().Be(AgentRunStatus.Succeeded);
        await _executor.Received(1).ExecuteAsync(run, Arg.Any<CancellationToken>());
        await _unitOfWork.Received().CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Segunda execução em Succeeded é idempotente e não chama o executor de novo.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoJaSucceeded_DeveSerIdempotente()
    {
        var run = await SeedAsync(AgentRunStatus.Succeeded);
        var handler = CreateHandler();

        var result = await handler.Handle(new ExecuteAgentRunCommand(run.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        run.Status.Should().Be(AgentRunStatus.Succeeded);
        await _executor.DidNotReceive().ExecuteAsync(Arg.Any<AgentRun>(), Arg.Any<CancellationToken>());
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
    }

    /// <summary>
    /// Falha de negócio do executor marca a corrida Failed com o código estável.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoExecutorFalha_DeveMarcarFailed()
    {
        var run = await SeedAsync(AgentRunStatus.Queued);
        _executor.ExecuteAsync(Arg.Any<AgentRun>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure(Error.Failure("Agents.ProposalInvalid", "Payload vazio.")));
        var handler = CreateHandler();

        var result = await handler.Handle(new ExecuteAgentRunCommand(run.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Agents.ProposalInvalid");
        run.Status.Should().Be(AgentRunStatus.Failed);
        run.FailureCode.Should().Be("Agents.ProposalInvalid");
    }

    /// <summary>
    /// Falha transitória não conclui a corrida, para o consumidor reagendar a outbox.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoFalhaTransitoria_NaoDeveMarcarFailed()
    {
        var run = await SeedAsync(AgentRunStatus.Queued);
        _executor.ExecuteAsync(Arg.Any<AgentRun>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure(new TransientRunFailure()));
        var handler = CreateHandler();

        var result = await handler.Handle(new ExecuteAgentRunCommand(run.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().BeAssignableTo<ITransientIntegrationFailure>();
        run.Status.Should().Be(AgentRunStatus.Running);
    }

    private ExecuteAgentRunCommandHandler CreateHandler() =>
        new(_runs, _unitOfWork, _executor);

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
}
