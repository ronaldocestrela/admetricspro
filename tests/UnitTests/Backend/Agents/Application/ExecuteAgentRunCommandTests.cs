using Agents.Application.Abstractions;
using Agents.Application.Proposals;
using Agents.Application.Runs;
using Agents.Application.Runs.Commands.ExecuteAgentRun;
using Agents.Domain;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;
using Agents.Domain.Usage;
using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Domain.Primitives;
using BuildingBlocks.Domain.Tenants;
using BuildingBlocks.Infrastructure.MultiTenancy;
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
    private readonly InMemoryAgentUsageLedgerRepository _ledger = new();
    private readonly StubAgentsFeaturePolicy _features = new();
    private readonly ITenantContextAccessor _tenants = Substitute.For<ITenantContextAccessor>();

    /// <summary>
    /// Inicializa o executor falso com o JSON mínimo aceito.
    /// </summary>
    public ExecuteAgentRunCommandTests()
    {
        _unitOfWork.CommitAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(1));
        _executor.ExecuteAsync(Arg.Any<AgentRun>(), Arg.Any<CancellationToken>())
            .Returns(AgentRunExecutionOutcome.Success(MinimumPayload, providerCalled: true, UsageForSeo()));
        _tenants.TenantContext.Returns(TenantContext.Create(
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            null,
            TenantResolutionSource.Header));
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
        await _executor.DidNotReceive().CompensateAsync(Arg.Any<AgentRun>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Payload vazio completa a corrida como Failed com Agents.ProposalInvalid e não grava proposta.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoPayloadVazio_DeveFalharSemGravarProposta()
    {
        var run = await SeedAsync(AgentRunStatus.Queued);
        _executor.ExecuteAsync(Arg.Any<AgentRun>(), Arg.Any<CancellationToken>())
            .Returns(AgentRunExecutionOutcome.Success(string.Empty, providerCalled: true, UsageForSeo()));
        var handler = CreateHandler();

        var result = await handler.Handle(new ExecuteAgentRunCommand(run.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.ProposalInvalid.Code);
        run.Status.Should().Be(AgentRunStatus.Failed);
        run.FailureCode.Should().Be(AgentsErrors.ProposalInvalid.Code);
        _proposals.Items.Should().BeEmpty();
        await _executor.Received(1).CompensateAsync(run, Arg.Any<CancellationToken>());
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
            .Returns(AgentRunExecutionOutcome.Failure(
                Error.Failure("Agents.ProposalInvalid", "Payload vazio."),
                providerCalled: false,
                AgentUsageReport.Zero));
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
            .Returns(AgentRunExecutionOutcome.Failure(new TransientRunFailure(), providerCalled: true, UsageForSeo()));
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

    /// <summary>
    /// Sucesso liquida a reserva com o uso reportado pelo adaptador.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoSucceeded_DeveLiquidarReservaComUsoReportado()
    {
        var run = await SeedAsync(AgentRunStatus.Queued);
        await SeedHeldReservationAsync(run.Id, AgentUsageClass.LanguageTokens, 8_000);
        _executor.ExecuteAsync(Arg.Any<AgentRun>(), Arg.Any<CancellationToken>())
            .Returns(AgentRunExecutionOutcome.Success(
                MinimumPayload,
                providerCalled: true,
                new AgentUsageReport(3_000, 0, 0, 0)));
        var handler = CreateHandler();

        var result = await handler.Handle(new ExecuteAgentRunCommand(run.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _ledger.Consumed(AgentUsageClass.LanguageTokens).Should().Be(3_000);
        _ledger.Held(AgentUsageClass.LanguageTokens).Should().Be(0);
        _ledger.Reservations.Should().ContainSingle(item => item.Status == AgentUsageReservationStatus.Settled);
    }

    /// <summary>
    /// Falha antes do provedor libera a reserva sem consumo.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoFalhaAntesDoProvedor_DeveLiberarReserva()
    {
        var run = await SeedAsync(AgentRunStatus.Queued);
        await SeedHeldReservationAsync(run.Id, AgentUsageClass.LanguageTokens, 8_000);
        _executor.ExecuteAsync(Arg.Any<AgentRun>(), Arg.Any<CancellationToken>())
            .Returns(AgentRunExecutionOutcome.Failure(
                Error.Failure("Agents.ProposalInvalid", "Sem provedor."),
                providerCalled: false,
                AgentUsageReport.Zero));
        var handler = CreateHandler();

        var result = await handler.Handle(new ExecuteAgentRunCommand(run.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        _ledger.Held(AgentUsageClass.LanguageTokens).Should().Be(0);
        _ledger.Consumed(AgentUsageClass.LanguageTokens).Should().Be(0);
        _ledger.Reservations.Should().ContainSingle(item => item.Status == AgentUsageReservationStatus.Released);
    }

    /// <summary>
    /// Falha transitória conserva a reserva held.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoFalhaTransitoria_DeveManterReservaHeld()
    {
        var run = await SeedAsync(AgentRunStatus.Queued);
        await SeedHeldReservationAsync(run.Id, AgentUsageClass.LanguageTokens, 8_000);
        _executor.ExecuteAsync(Arg.Any<AgentRun>(), Arg.Any<CancellationToken>())
            .Returns(AgentRunExecutionOutcome.Failure(new TransientRunFailure(), providerCalled: true, UsageForSeo()));
        var handler = CreateHandler();

        var result = await handler.Handle(new ExecuteAgentRunCommand(run.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        _ledger.Held(AgentUsageClass.LanguageTokens).Should().Be(8_000);
        _ledger.Reservations.Should().ContainSingle(item => item.Status == AgentUsageReservationStatus.Held);
    }

    /// <summary>
    /// Kill switch de dispatch falha a corrida sem chamar o executor e libera a reserva.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoDispatchKilled_DeveFalharSemExecutorELiberarReserva()
    {
        var run = await SeedAsync(AgentRunStatus.Queued);
        await SeedHeldReservationAsync(run.Id, AgentUsageClass.LanguageTokens, 8_000);
        _features.DispatchKilled = true;
        var handler = CreateHandler();

        var result = await handler.Handle(new ExecuteAgentRunCommand(run.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.DispatchKilled.Code);
        result.Error.Type.Should().Be(ErrorType.Conflict);
        run.Status.Should().Be(AgentRunStatus.Failed);
        run.FailureCode.Should().Be(AgentsErrors.DispatchKilled.Code);
        await _executor.DidNotReceive().ExecuteAsync(Arg.Any<AgentRun>(), Arg.Any<CancellationToken>());
        await _executor.DidNotReceive().CompensateAsync(Arg.Any<AgentRun>(), Arg.Any<CancellationToken>());
        _proposals.Items.Should().BeEmpty();
        _ledger.Held(AgentUsageClass.LanguageTokens).Should().Be(0);
        _ledger.Reservations.Should().ContainSingle(item => item.Status == AgentUsageReservationStatus.Released);
    }

    /// <summary>
    /// Kill switch de mutações pagas não impede a proposta de um kind pago.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoPaidMutationsKilled_DeveMaterializarPropostaPaga()
    {
        var queued = AgentRun.Queue(Guid.NewGuid(), AgentKind.PaidMeta, "paid-key", Guid.NewGuid());
        queued.IsSuccess.Should().BeTrue();
        await _runs.AddAsync(queued.Value, CancellationToken.None);
        _features.PaidMutationsKilled = true;
        var handler = CreateHandler();

        var result = await handler.Handle(new ExecuteAgentRunCommand(queued.Value.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        queued.Value.Status.Should().Be(AgentRunStatus.Succeeded);
        _proposals.Items.Should().ContainSingle();
        await _executor.Received(1).ExecuteAsync(queued.Value, Arg.Any<CancellationToken>());
    }

    private ExecuteAgentRunCommandHandler CreateHandler(IProposalGateRegistry? gates = null) =>
        new(_runs, _proposals, _unitOfWork, _executor, gates ?? _gates, _ledger, _features, _tenants);

    private static AgentUsageReport UsageForSeo() => new(8_000, 0, 0, 1);

    private async Task SeedHeldReservationAsync(Guid runId, AgentUsageClass usageClass, int units)
    {
        var month = await _ledger.GetOrCreateMonthAsync(2026, 12, usageClass, CancellationToken.None);
        month.AddReserved(units);
        var reservation = AgentUsageReservation.Hold(runId, usageClass, units, 2026, 12).Value;
        await _ledger.AddReservationAsync(reservation, CancellationToken.None);
        await _ledger.UpdateMonthAsync(month, CancellationToken.None);
    }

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

        /// <inheritdoc />
        public Task<IReadOnlyList<AgentProposal>> ListPendingByWorkspaceAsync(
            Guid workspaceId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<AgentProposal> pending = Items
                .Where(proposal => proposal.WorkspaceId == workspaceId && proposal.Status == ProposalStatus.PendingApproval)
                .ToList();
            return Task.FromResult(pending);
        }
    }

    private sealed class InMemoryAgentUsageLedgerRepository : IAgentUsageLedgerRepository
    {
        private readonly Dictionary<(int Year, int Month, AgentUsageClass Class), AgentUsageMonth> _months = [];
        private readonly List<AgentUsageReservation> _reservations = [];

        public IReadOnlyList<AgentUsageReservation> Reservations => _reservations;

        public int Held(AgentUsageClass usageClass) =>
            _months.Values.Where(month => month.Class == usageClass).Sum(month => month.ReservedUnits);

        public int Consumed(AgentUsageClass usageClass) =>
            _months.Values.Where(month => month.Class == usageClass).Sum(month => month.ConsumedUnits);

        /// <inheritdoc />
        public Task<AgentUsageMonth> GetOrCreateMonthAsync(
            int year,
            int month,
            AgentUsageClass usageClass,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var key = (year, month, usageClass);
            if (!_months.TryGetValue(key, out var row))
            {
                row = AgentUsageMonth.Open(year, month, usageClass);
                _months[key] = row;
            }

            return Task.FromResult(row);
        }

        /// <inheritdoc />
        public Task AddReservationAsync(AgentUsageReservation reservation, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _reservations.Add(reservation);
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task<IReadOnlyList<AgentUsageReservation>> ListByRunIdAsync(
            Guid runId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<AgentUsageReservation> listed = _reservations.Where(item => item.RunId == runId).ToList();
            return Task.FromResult(listed);
        }

        /// <inheritdoc />
        public Task UpdateMonthAsync(AgentUsageMonth month, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _months[(month.PeriodYear, month.PeriodMonth, month.Class)] = month;
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task UpdateReservationAsync(AgentUsageReservation reservation, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }
}
