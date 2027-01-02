using Agents.Application.Abstractions;
using Agents.Application.Messaging;
using Agents.Application.Runs;
using Agents.Application.Runs.Commands.EnqueueAgentRun;
using Agents.Application.Runs.Commands.ExecuteAgentRun;
using Agents.Domain;
using Agents.Domain.Dossiers;
using Agents.Domain.Handoffs;
using Agents.Domain.Runs;
using Agents.Domain.Usage;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;
using BuildingBlocks.Domain.Messaging;
using BuildingBlocks.Domain.Primitives;
using BuildingBlocks.Infrastructure.MultiTenancy;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace UnitTests.Backend.Agents.Application;

/// <summary>
/// Testes do comando que enfileira uma execução com dossiê vigente e outbox na mesma transação.
/// </summary>
public sealed class EnqueueAgentRunCommandTests
{
    private readonly Guid _workspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private readonly Guid _tenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private readonly Guid _correlationId = Guid.Parse("3fa85f64-5717-4562-b3fc-2c963f66afa6");
    private const string InputHash = "dossier-input-hash";
    private readonly InMemoryClientDossierRepository _dossiers = new();
    private readonly InMemoryAgentHandoffRepository _handoffs = new();
    private readonly InMemoryAgentRunRepository _runs = new();
    private readonly RecordingCommitter _committer = new();
    private readonly InMemoryAgentUsageLedgerRepository _ledger = new();
    private readonly ITenantContextAccessor _tenants = Substitute.For<ITenantContextAccessor>();
    private readonly IMessagingFeatureGate _messaging = Substitute.For<IMessagingFeatureGate>();
    private readonly ICommandBus _sender = Substitute.For<ICommandBus>();
    private readonly TimeProvider _clock = new FrozenTimeProvider(new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero));
    private readonly StubAgentsFeaturePolicy _features = new();

    /// <summary>
    /// Inicializa o tenant resolvido usado pelos caminhos que gravam outbox.
    /// </summary>
    public EnqueueAgentRunCommandTests()
    {
        _tenants.TenantContext.Returns(TenantContext.Create(_tenantId, null, TenantResolutionSource.Header));
        _messaging.IsEnabled.Returns(true);
    }

    /// <summary>
    /// O comando exige agents.runs.write no workspace informado.
    /// </summary>
    [Fact]
    public void Command_DeveExigirPermissaoAgentsRunsWrite()
    {
        var attribute = typeof(EnqueueAgentRunCommand)
            .GetCustomAttributes(typeof(RequireTenantPermissionAttribute), inherit: true)
            .Cast<RequireTenantPermissionAttribute>()
            .Single();

        attribute.Permission.Should().Be(TenantPermission.AgentsRunsWrite);
        attribute.WorkspaceIdProperty.Should().Be(nameof(EnqueueAgentRunCommand.WorkspaceId));
    }

    /// <summary>
    /// Com messaging desligado, a linha nova é executada no processo depois do commit.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoMessagingDesligado_DeveExecutarNoProcessoDepoisDoCommit()
    {
        await SeedDossierAsync();
        _messaging.IsEnabled.Returns(false);
        _sender.SendAsync(Arg.Any<ExecuteAgentRunCommand>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var command = call.Arg<ExecuteAgentRunCommand>();
                var run = _committer.Commits.Single(item => item.Run.Id == command.RunId).Run;
                run.MarkRunning().IsSuccess.Should().BeTrue();
                run.Complete().IsSuccess.Should().BeTrue();
                return Task.FromResult(Result.Success());
            });
        var handler = CreateHandler();

        var result = await handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(AgentRunStatus.Succeeded);
        await _sender.Received(1).SendAsync(Arg.Any<ExecuteAgentRunCommand>(), Arg.Any<CancellationToken>());
        _committer.Commits.Should().ContainSingle();
    }

    /// <summary>
    /// Com messaging ligado, o handler não executa a corrida no processo.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoMessagingLigado_NaoDeveExecutarNoProcesso()
    {
        await SeedDossierAsync();
        var handler = CreateHandler();

        var result = await handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(AgentRunStatus.Queued);
        await _sender.DidNotReceive().SendAsync(Arg.Any<ExecuteAgentRunCommand>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Replay de sucesso e conflito ativo não disparam o executor in-process.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoReplayOuConflito_NaoDeveExecutarNoProcesso()
    {
        await SeedRunAsync(AgentRunStatus.Succeeded, attempt: 1);
        _messaging.IsEnabled.Returns(false);
        var handler = CreateHandler();

        await handler.Handle(ValidCommand(), CancellationToken.None);
        await handler.Handle(ValidCommand(), CancellationToken.None);

        await _sender.DidNotReceive().SendAsync(Arg.Any<ExecuteAgentRunCommand>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Workspace vazio falha sem consultar repositório nem gravar outbox.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoWorkspaceVazio_DeveFalharSemRepositorioNemCommit()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(ValidCommand() with { WorkspaceId = Guid.Empty }, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.WorkspaceRequired.Code);
        _dossiers.GetCalls.Should().Be(0);
        _runs.GetLatestCalls.Should().Be(0);
        _committer.Commits.Should().BeEmpty();
    }

    /// <summary>
    /// Hash fora do contrato falha antes de consultar o dossiê ou a corrida.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoHashInvalido_DeveFalharSemRepositorioNemCommit()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(ValidCommand() with { InputHash = "ab:c" }, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.IdempotencyKeyInvalid.Code);
        _dossiers.GetCalls.Should().Be(0);
        _runs.GetLatestCalls.Should().Be(0);
        _committer.Commits.Should().BeEmpty();
    }

    /// <summary>
    /// POST genérico recusa ImageGeneration; a corrida nasce só pelo post orgânico.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoImageGeneration_DeveRetornarKindRequiresSocialTrigger()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            ValidCommand() with { Kind = AgentKind.ImageGeneration },
            CancellationToken.None);

        result.Error.Code.Should().Be(AgentsErrors.KindRequiresSocialTrigger.Code);
        _dossiers.GetCalls.Should().Be(0);
        _committer.Commits.Should().BeEmpty();
    }

    /// <summary>
    /// POST genérico recusa VideoGeneration; a corrida nasce só pelo post orgânico.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoVideoGeneration_DeveRetornarKindRequiresSocialTrigger()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            ValidCommand() with { Kind = AgentKind.VideoGeneration },
            CancellationToken.None);

        result.Error.Code.Should().Be(AgentsErrors.KindRequiresSocialTrigger.Code);
        _dossiers.GetCalls.Should().Be(0);
        _committer.Commits.Should().BeEmpty();
    }

    /// <summary>
    /// Sem dossiê vigente e sem corrida anterior, a fila não abre.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoDossieAusente_DeveRetornarDossierNotFoundSemCommit()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.DossierNotFound.Code);
        result.Error.Type.Should().Be(ErrorType.NotFound);
        _committer.Commits.Should().BeEmpty();
        _runs.All.Should().BeEmpty();
    }

    /// <summary>
    /// Corrida já enfileirada ou em andamento devolve o mesmo identificador e não abre outra linha.
    /// </summary>
    [Theory]
    [InlineData(AgentRunStatus.Queued)]
    [InlineData(AgentRunStatus.Running)]
    public async Task Handle_QuandoChaveAtiva_DeveRetornarRunInProgressComMesmoRunId(AgentRunStatus status)
    {
        var existing = await SeedRunAsync(status, attempt: 2);
        var handler = CreateHandler();

        var result = await handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Agents.RunInProgress");
        result.Error.Type.Should().Be(ErrorType.Conflict);
        var conflict = result.Error.Should().BeOfType<AgentRunInProgressError>().Subject;
        conflict.RunId.Should().Be(existing.Id);
        _dossiers.GetCalls.Should().Be(0);
        _committer.Commits.Should().BeEmpty();
        _runs.All.Should().ContainSingle();
    }

    /// <summary>
    /// A linha de maior tentativa decide o conflito, mesmo que uma anterior tenha falhado.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoUltimaTentativaEstaAtiva_DeveDevolverORunIdDela()
    {
        await SeedRunAsync(AgentRunStatus.Failed, attempt: 1);
        var active = await SeedRunAsync(AgentRunStatus.Running, attempt: 4);
        var handler = CreateHandler();

        var result = await handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().BeOfType<AgentRunInProgressError>().Which.RunId.Should().Be(active.Id);
        _committer.Commits.Should().BeEmpty();
        _runs.All.Should().HaveCount(2);
    }

    /// <summary>
    /// Corrida já sucedida devolve o snapshot e não grava segunda linha nem outbox.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoChaveSuccedida_DeveDevolverSnapshotSemSegundaLinha()
    {
        var existing = await SeedRunAsync(AgentRunStatus.Succeeded, attempt: 2);
        _tenants.TenantContext.Returns(TenantContext.Empty);
        var handler = CreateHandler();

        var result = await handler.Handle(ValidCommand() with { CorrelationId = Guid.NewGuid() }, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.RunId.Should().Be(existing.Id);
        result.Value.Status.Should().Be(AgentRunStatus.Succeeded);
        result.Value.Attempt.Should().Be(2);
        _dossiers.GetCalls.Should().Be(0);
        _committer.Commits.Should().BeEmpty();
        _runs.All.Should().ContainSingle();
    }

    /// <summary>
    /// Corrida falha abre outra tentativa, conserva a anterior e grava outbox só com tenant e run.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoUltimaCorridaFalhou_DeveAbrirNovaTentativaEOutbox()
    {
        await SeedDossierAsync();
        var failed = await SeedRunAsync(AgentRunStatus.Failed, attempt: 2);
        var handler = CreateHandler();

        var result = await handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.RunId.Should().NotBe(failed.Id);
        result.Value.Status.Should().Be(AgentRunStatus.Queued);
        result.Value.Attempt.Should().Be(3);
        failed.Status.Should().Be(AgentRunStatus.Failed);
        failed.Attempt.Should().Be(2);

        _committer.Commits.Should().ContainSingle();
        var (run, message, _) = _committer.Commits[0];
        run.Id.Should().Be(result.Value.RunId);
        run.Attempt.Should().Be(3);
        run.CorrelationId.Should().Be(_correlationId);
        run.IdempotencyKey.Should().Be(ExpectedKey());
        message.MessageType.Should().Be(AgentsIntegrationMessageTypes.RunRequested);
        message.TenantId.Should().Be(_tenantId);
        AssertOutboxHasNoSecrets(message, result.Value.RunId);
    }

    /// <summary>
    /// Sem dossiê vigente, uma corrida já falha não autoriza nova tentativa.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoDossieAusenteECorridaFalhou_DeveRetornarDossierNotFound()
    {
        var failed = await SeedRunAsync(AgentRunStatus.Failed, attempt: 1);
        var handler = CreateHandler();

        var result = await handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.DossierNotFound.Code);
        failed.Status.Should().Be(AgentRunStatus.Failed);
        _committer.Commits.Should().BeEmpty();
        _runs.All.Should().ContainSingle();
    }

    /// <summary>
    /// A primeira fila exige dossiê vigente, tenant resolvido e uma única linha de outbox.
    /// </summary>
    [Fact]
    public async Task Handle_PrimeiraChamada_DeveEnfileirarTentativa1ComOutbox()
    {
        await SeedDossierAsync();
        var handler = CreateHandler();

        var result = await handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(AgentRunStatus.Queued);
        result.Value.Attempt.Should().Be(1);
        _committer.Commits.Should().ContainSingle();
        _committer.Commits[0].Run.Id.Should().Be(result.Value.RunId);
        _committer.Commits[0].Run.Kind.Should().Be(AgentKind.Seo);
        AssertOutboxHasNoSecrets(_committer.Commits[0].Message, result.Value.RunId);
    }

    /// <summary>
    /// SocialIdeation ou PaidMeta sem handoff vigente devolve Agents.HandoffStale e não grava outbox.
    /// </summary>
    [Theory]
    [InlineData(AgentKind.SocialIdeation)]
    [InlineData(AgentKind.PaidMeta)]
    public async Task Handle_SocialOuPagoSemHandoff_DeveRetornarHandoffStaleSemOutbox(AgentKind kind)
    {
        await SeedDossierAsync();
        var handler = CreateHandler();

        var result = await handler.Handle(ValidCommand() with { Kind = kind }, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.HandoffStale.Code);
        result.Error.Type.Should().Be(ErrorType.Conflict);
        _committer.Commits.Should().BeEmpty();
        _runs.All.Should().BeEmpty();
    }

    /// <summary>
    /// Handoff Stale do destino devolve Agents.HandoffStale.
    /// </summary>
    [Fact]
    public async Task Handle_HandoffStaleDoDestino_DeveRetornarHandoffStale()
    {
        await SeedDossierAsync();
        var stale = await SeedHandoffAsync(AgentKind.SocialIdeation, stale: true);
        var handler = CreateHandler();

        var result = await handler.Handle(
            ValidCommand() with { Kind = AgentKind.SocialIdeation },
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.HandoffStale.Code);
        stale.Status.Should().Be(HandoffStatus.Stale);
        _committer.Commits.Should().BeEmpty();
    }

    /// <summary>
    /// Handoff vigente do destino autoriza a fila.
    /// </summary>
    [Theory]
    [InlineData(AgentKind.SocialIdeation)]
    [InlineData(AgentKind.PaidMeta)]
    public async Task Handle_HandoffVigenteDoDestino_DeveEnfileirar(AgentKind kind)
    {
        await SeedDossierAsync();
        await SeedHandoffAsync(kind, stale: false);
        var handler = CreateHandler();

        var result = await handler.Handle(ValidCommand() with { Kind = kind }, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(AgentRunStatus.Queued);
        _committer.Commits.Should().ContainSingle();
        _committer.Commits[0].Run.Kind.Should().Be(kind);
    }

    /// <summary>
    /// PaidGoogle com handoff só de PaidMeta devolve Agents.HandoffStale.
    /// </summary>
    [Fact]
    public async Task Handle_PaidGoogleComHandoffSomentePaidMeta_DeveRetornarHandoffStale()
    {
        await SeedDossierAsync();
        await SeedHandoffAsync(AgentKind.PaidMeta, stale: false);
        var handler = CreateHandler();

        var result = await handler.Handle(
            ValidCommand() with { Kind = AgentKind.PaidGoogle },
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.HandoffStale.Code);
        _committer.Commits.Should().BeEmpty();
    }

    /// <summary>
    /// Seo e Strategist continuam exigindo só o dossiê vigente.
    /// </summary>
    [Theory]
    [InlineData(AgentKind.Seo)]
    [InlineData(AgentKind.Strategist)]
    public async Task Handle_SeoOuStrategist_NaoExigeHandoff(AgentKind kind)
    {
        await SeedDossierAsync();
        var handler = CreateHandler();

        var result = await handler.Handle(ValidCommand() with { Kind = kind }, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(AgentRunStatus.Queued);
        _committer.Commits.Should().ContainSingle();
        _committer.Commits[0].Run.Kind.Should().Be(kind);
    }

    /// <summary>
    /// Replay de SocialIdeation sucedido devolve o snapshot mesmo com handoff já Stale.
    /// </summary>
    [Fact]
    public async Task Handle_ReplaySocialIdeationSuccedido_DeveDevolverSnapshotMesmoComHandoffStale()
    {
        await SeedHandoffAsync(AgentKind.SocialIdeation, stale: true);
        var key = AgentRunIdempotencyKey.Create(_workspaceId, AgentKind.SocialIdeation, InputHash).Value;
        var existing = AgentRun.Queue(_workspaceId, AgentKind.SocialIdeation, key, _correlationId, attempt: 2).Value;
        existing.MarkRunning().IsSuccess.Should().BeTrue();
        existing.Complete().IsSuccess.Should().BeTrue();
        await _runs.AddAsync(existing, CancellationToken.None);
        _tenants.TenantContext.Returns(TenantContext.Empty);
        var handler = CreateHandler();

        var result = await handler.Handle(
            ValidCommand() with { Kind = AgentKind.SocialIdeation, CorrelationId = Guid.NewGuid() },
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.RunId.Should().Be(existing.Id);
        result.Value.Status.Should().Be(AgentRunStatus.Succeeded);
        _dossiers.GetCalls.Should().Be(0);
        _committer.Commits.Should().BeEmpty();
        _runs.All.Should().ContainSingle();
    }

    /// <summary>
    /// Conflito de unicidade no commit relê a corrida ativa e devolve o mesmo <c>runId</c>.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoCommitConflitaComCorridaAtiva_DeveRelerERetornarRunInProgress()
    {
        await SeedDossierAsync();
        var winner = AgentRun.Queue(_workspaceId, AgentKind.Seo, ExpectedKey(), _correlationId).Value;
        var committer = new ConflictingCommitter(_runs, winner);
        var handler = new EnqueueAgentRunCommandHandler(
            _dossiers,
            _runs,
            _handoffs,
            committer,
            _ledger,
            _tenants,
            _messaging,
            _sender,
            _clock,
            _features);

        var result = await handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Agents.RunInProgress");
        result.Error.Should().BeOfType<AgentRunInProgressError>().Which.RunId.Should().Be(winner.Id);
        committer.Calls.Should().Be(1);
        _runs.All.Should().ContainSingle(run => run.Id == winner.Id);
        await _sender.DidNotReceive().SendAsync(Arg.Any<ExecuteAgentRunCommand>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Sem tenant resolvido a criação não grava corrida nem outbox.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoTenantAusenteNaCriacao_DeveFalharSemCommit()
    {
        await SeedDossierAsync();
        _tenants.TenantContext.Returns(TenantContext.Empty);
        var handler = CreateHandler();

        var result = await handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(MessagingErrors.TenantRequired.Code);
        _committer.Commits.Should().BeEmpty();
    }

    /// <summary>
    /// Teto estourado devolve Agents.QuotaExceeded antes de gravar outbox.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoTetoEstoura_DeveRetornarQuotaExceededSemOutbox()
    {
        await SeedDossierAsync();
        var handler = CreateHandler();
        var command = ValidCommand() with { MonthlySiteCrawls = 0 };

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.QuotaExceeded.Code);
        _committer.Commits.Should().BeEmpty();
        _ledger.Reservations.Should().BeEmpty();
    }

    /// <summary>
    /// Replay de corrida Succeeded não reserva de novo, mesmo com teto zerado.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoReplaySucceeded_NaoDeveConsumirCota()
    {
        await SeedRunAsync(AgentRunStatus.Succeeded, 1);
        var handler = CreateHandler();
        var command = ValidCommand() with
        {
            MonthlyLanguageTokens = 0,
            MonthlyImages = 0,
            MonthlyVideoSeconds = 0,
            MonthlySiteCrawls = 0,
        };

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _committer.Commits.Should().BeEmpty();
        _ledger.GetMonthCalls.Should().Be(0);
        _ledger.Reservations.Should().BeEmpty();
    }

    /// <summary>
    /// Corrida nova reserva as unidades pessimistas do kind no mês UTC corrente.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoCriaCorrida_DeveReservarUnidadesDoKind()
    {
        await SeedDossierAsync();
        var handler = CreateHandler();

        var result = await handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _committer.Commits.Should().ContainSingle();
        _committer.Commits[0].Reservations.Should().HaveCount(2);
        _ledger.Held(AgentUsageClass.SiteCrawl).Should().Be(1);
        _ledger.Held(AgentUsageClass.LanguageTokens).Should().Be(8_000);
    }

    /// <summary>
    /// Com <c>agents.studio</c> desligada, a corrida nova devolve Agents.AgentDisabled sem outbox.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoStudioDesligado_DeveRetornarAgentDisabledSemOutbox()
    {
        await SeedDossierAsync();
        _features.StudioEnabled = false;
        var handler = CreateHandler();

        var result = await handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.AgentDisabled.Code);
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        _dossiers.GetCalls.Should().Be(0);
        _committer.Commits.Should().BeEmpty();
        _ledger.Reservations.Should().BeEmpty();
    }

    /// <summary>
    /// Flag do kind desligada recusa só aquele kind.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoFlagDoKindDesligada_DeveRetornarAgentDisabledSemOutbox()
    {
        await SeedDossierAsync();
        _features.DisabledKinds.Add(AgentKind.Seo);
        var handler = CreateHandler();

        var seo = await handler.Handle(ValidCommand(), CancellationToken.None);
        var strategist = await handler.Handle(ValidCommand() with { Kind = AgentKind.Strategist }, CancellationToken.None);

        seo.IsFailure.Should().BeTrue();
        seo.Error.Code.Should().Be(AgentsErrors.AgentDisabled.Code);
        strategist.IsSuccess.Should().BeTrue();
        _committer.Commits.Should().ContainSingle();
        _committer.Commits[0].Run.Kind.Should().Be(AgentKind.Strategist);
    }

    /// <summary>
    /// Replay de Succeeded devolve o snapshot mesmo com as flags agora desligadas.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoReplaySucceededComFlagsDesligadas_DeveDevolverSnapshot()
    {
        var existing = await SeedRunAsync(AgentRunStatus.Succeeded, 1);
        _features.StudioEnabled = false;
        var handler = CreateHandler();

        var result = await handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.RunId.Should().Be(existing.Id);
        result.Value.Status.Should().Be(AgentRunStatus.Succeeded);
        _committer.Commits.Should().BeEmpty();
    }

    /// <summary>
    /// A flag de auto-apply não bloqueia o enqueue de kind pago.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoAutoApplyDesligado_NaoDeveBloquearKindPago()
    {
        await SeedDossierAsync();
        await SeedHandoffAsync(AgentKind.PaidMeta, stale: false);
        _features.AutoApplyEnabled = false;
        var handler = CreateHandler();

        var result = await handler.Handle(ValidCommand() with { Kind = AgentKind.PaidMeta }, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(AgentRunStatus.Queued);
        _committer.Commits.Should().ContainSingle();
    }

    private void AssertOutboxHasNoSecrets(IntegrationOutboxMessage message, Guid runId)
    {
        var envelope = IntegrationEventEnvelopeSerializer.Deserialize(message.PayloadJson);
        envelope.IsSuccess.Should().BeTrue(envelope.IsFailure ? envelope.Error.Description : string.Empty);
        envelope.Value.MessageType.Should().Be(AgentsIntegrationMessageTypes.RunRequested);
        envelope.Value.CorrelationId.Should().Be(_correlationId);
        envelope.Value.TenantId.Should().Be(_tenantId);
        envelope.Value.Payload.TryGetProperty("runId", out var runIdProperty).Should().BeTrue();
        runIdProperty.GetGuid().Should().Be(runId);
        envelope.Value.Payload.TryGetProperty("tenantId", out var tenantProperty).Should().BeTrue();
        tenantProperty.GetGuid().Should().Be(_tenantId);
        envelope.Value.Payload.EnumerateObject().Select(property => property.Name)
            .Should().BeEquivalentTo(["tenantId", "runId"]);

        var json = message.PayloadJson;
        json.Should().NotContain(InputHash);
        json.Contains("prompt", StringComparison.OrdinalIgnoreCase).Should().BeFalse();
        json.Contains("token", StringComparison.OrdinalIgnoreCase).Should().BeFalse();
        json.Contains("connectionString", StringComparison.OrdinalIgnoreCase).Should().BeFalse();
        json.Contains("password", StringComparison.OrdinalIgnoreCase).Should().BeFalse();
        json.Contains("apiKey", StringComparison.OrdinalIgnoreCase).Should().BeFalse();
    }

    private EnqueueAgentRunCommandHandler CreateHandler() =>
        new(_dossiers, _runs, _handoffs, _committer, _ledger, _tenants, _messaging, _sender, _clock, _features);

    private async Task<AgentHandoff> SeedHandoffAsync(AgentKind destination, bool stale)
    {
        var opened = AgentHandoff.Open(
            _workspaceId,
            Guid.NewGuid(),
            AgentKind.Strategist,
            destination,
            DateTime.UtcNow);
        opened.IsSuccess.Should().BeTrue();
        if (stale)
        {
            opened.Value.MarkStale().IsSuccess.Should().BeTrue();
        }

        await _handoffs.AddAsync(opened.Value, CancellationToken.None);
        return opened.Value;
    }

    private EnqueueAgentRunCommand ValidCommand() =>
        new(_workspaceId, AgentKind.Seo, InputHash, _correlationId, 1_000_000, 200, 1_800, 100);

    private string ExpectedKey()
    {
        var key = AgentRunIdempotencyKey.Create(_workspaceId, AgentKind.Seo, InputHash);
        key.IsSuccess.Should().BeTrue();
        return key.Value;
    }

    private async Task SeedDossierAsync()
    {
        var created = ClientDossier.Create(
            _workspaceId,
            "https://cliente.example/oferta",
            "Consultoria de tráfego pago",
            "Agências de médio porte no Brasil",
            5000m,
            [AcquisitionChannel.MetaAds],
            "Brasil",
            "São Paulo",
            [],
            [],
            []);
        created.IsSuccess.Should().BeTrue();
        await _dossiers.AddAsync(created.Value, CancellationToken.None);
    }

    private async Task<AgentRun> SeedRunAsync(AgentRunStatus status, int attempt)
    {
        var queued = AgentRun.Queue(_workspaceId, AgentKind.Seo, ExpectedKey(), _correlationId, attempt);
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

    private sealed class RecordingCommitter : IAgentRunEnqueueCommitter
    {
        public List<(AgentRun Run, IntegrationOutboxMessage Message, IReadOnlyList<AgentUsageReservation> Reservations)> Commits { get; } = [];

        /// <inheritdoc />
        public Task<Result> CommitQueuedAsync(
            AgentRun run,
            IntegrationOutboxMessage outboxMessage,
            IReadOnlyList<AgentUsageReservation> reservations,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Commits.Add((run, outboxMessage, reservations));
            return Task.FromResult(Result.Success());
        }
    }

    /// <summary>
    /// Simula a corrida vencedora já gravada e devolve conflito de unicidade, sem o <c>runId</c>.
    /// </summary>
    private sealed class ConflictingCommitter : IAgentRunEnqueueCommitter
    {
        private readonly InMemoryAgentRunRepository _runs;
        private readonly AgentRun _winner;

        public ConflictingCommitter(InMemoryAgentRunRepository runs, AgentRun winner)
        {
            _runs = runs;
            _winner = winner;
        }

        public int Calls { get; private set; }

        /// <inheritdoc />
        public async Task<Result> CommitQueuedAsync(
            AgentRun run,
            IntegrationOutboxMessage outboxMessage,
            IReadOnlyList<AgentUsageReservation> reservations,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            await _runs.AddAsync(_winner, cancellationToken);
            return Result.Failure(Error.Conflict(
                "Agents.ActiveKeyConflict",
                "Outra requisição gravou a corrida ativa desta chave."));
        }
    }

    private sealed class InMemoryAgentRunRepository : IAgentRunRepository
    {
        private readonly List<AgentRun> _items = [];

        public int GetLatestCalls { get; private set; }

        public IReadOnlyList<AgentRun> All => _items;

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
            GetLatestCalls++;
            cancellationToken.ThrowIfCancellationRequested();
            var latest = _items
                .Where(run => run.WorkspaceId == workspaceId && run.Kind == kind && run.IdempotencyKey == idempotencyKey)
                .OrderByDescending(run => run.Attempt)
                .ThenByDescending(run => run.QueuedAtUtc)
                .FirstOrDefault();
            return Task.FromResult(latest);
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

    private sealed class InMemoryClientDossierRepository : IClientDossierRepository
    {
        private readonly List<ClientDossier> _items = [];

        public int GetCalls { get; private set; }

        /// <inheritdoc />
        public Task<ClientDossier?> GetCurrentByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default)
        {
            GetCalls++;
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

    private sealed class FrozenTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _utcNow;

        public FrozenTimeProvider(DateTimeOffset utcNow) => _utcNow = utcNow;

        public override DateTimeOffset GetUtcNow() => _utcNow;
    }

    private sealed class InMemoryAgentUsageLedgerRepository : IAgentUsageLedgerRepository
    {
        private readonly Dictionary<(int Year, int Month, AgentUsageClass Class), AgentUsageMonth> _months = [];
        private readonly List<AgentUsageReservation> _reservations = [];

        public int GetMonthCalls { get; private set; }

        public IReadOnlyList<AgentUsageReservation> Reservations => _reservations;

        public int Held(AgentUsageClass usageClass) =>
            _months.Values.Where(month => month.Class == usageClass).Sum(month => month.ReservedUnits);

        /// <inheritdoc />
        public Task<AgentUsageMonth> GetOrCreateMonthAsync(
            int year,
            int month,
            AgentUsageClass usageClass,
            CancellationToken cancellationToken = default)
        {
            GetMonthCalls++;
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
