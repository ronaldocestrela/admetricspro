using Agents.Application.Abstractions;
using Agents.Application.Messaging;
using Agents.Application.Runs;
using Agents.Application.Runs.Commands.EnqueueAgentRun;
using Agents.Application.Runs.Commands.ExecuteAgentRun;
using Agents.Application.Runs.Commands.ScheduleMonthlySiteAudits;
using Agents.Domain;
using Agents.Domain.Dossiers;
using Agents.Domain.Handoffs;
using Agents.Domain.Runs;
using Agents.Domain.Usage;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Messaging;
using BuildingBlocks.Domain.Primitives;
using BuildingBlocks.Domain.Tenants;
using BuildingBlocks.Infrastructure.MultiTenancy;
using FluentAssertions;
using NSubstitute;
using BuildGeoReportCommand = global::SiteIntelligence.Application.Reports.Commands.BuildGeoReport.BuildGeoReportCommand;
using BuildSeoReportCommand = global::SiteIntelligence.Application.Reports.Commands.BuildSeoReport.BuildSeoReportCommand;
using Xunit;

namespace UnitTests.Backend.Agents.Application;

/// <summary>
/// Testes do comando de sistema que enfileira corridas Seo e Geo no máximo uma vez por mês civil UTC.
/// </summary>
public sealed class ScheduleMonthlySiteAuditsCommandTests
{
    private readonly Guid _workspaceId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private readonly Guid _tenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private readonly InMemoryClientDossierRepository _dossiers = new();
    private readonly InMemoryAgentHandoffRepository _handoffs = new();
    private readonly InMemoryAgentRunRepository _runs = new();
    private readonly RecordingCommitter _committer;
    private readonly InMemoryAgentUsageLedgerRepository _ledger = new();
    private readonly ITenantContextAccessor _tenants = Substitute.For<ITenantContextAccessor>();
    private readonly IMessagingFeatureGate _messaging = Substitute.For<IMessagingFeatureGate>();
    private readonly ICommandBus _sender = Substitute.For<ICommandBus>();
    private readonly TimeProvider _clock = new FrozenTimeProvider(new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero));
    private readonly StubAgentsFeaturePolicy _features = new();

    /// <summary>
    /// Inicializa o tenant resolvido e o committer que persiste a corrida no repositório em memória.
    /// </summary>
    public ScheduleMonthlySiteAuditsCommandTests()
    {
        _tenants.TenantContext.Returns(TenantContext.Create(_tenantId, null, TenantResolutionSource.Header));
        _messaging.IsEnabled.Returns(true);
        _committer = new RecordingCommitter(_runs);
    }

    /// <summary>
    /// O comando de agenda é trabalho de sistema e não exige permissão de usuário.
    /// </summary>
    [Fact]
    public void Command_NaoDeveExigirPermissaoDeUsuario()
    {
        typeof(ScheduleMonthlySiteAuditsCommand)
            .GetCustomAttributes(typeof(RequireTenantPermissionAttribute), inherit: true)
            .Should()
            .BeEmpty();
    }

    /// <summary>
    /// Workspace com dossiê vigente e flags ligadas enfileira Seo e Geo com hash mensal.
    /// </summary>
    [Fact]
    public async Task Handle_ComDossieEFlags_DeveEnfileirarSeoEGeoComHashMensal()
    {
        await SeedDossierAsync(_workspaceId);
        var handler = CreateHandler();

        var result = await handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _committer.Commits.Should().HaveCount(2);
        _committer.Commits.Select(item => item.Run.Kind).Should().BeEquivalentTo([AgentKind.Seo, AgentKind.Geo]);
        _committer.Commits.Should().OnlyContain(item =>
            item.Message.MessageType == AgentsIntegrationMessageTypes.RunRequested);
        ExpectedKey(AgentKind.Seo, "seo-m202612").Should().Be(
            _committer.Commits.Single(item => item.Run.Kind == AgentKind.Seo).Run.IdempotencyKey);
        ExpectedKey(AgentKind.Geo, "geo-m202612").Should().Be(
            _committer.Commits.Single(item => item.Run.Kind == AgentKind.Geo).Run.IdempotencyKey);
        _runs.All.Should().NotContain(run => run.Kind == AgentKind.Strategist);
    }

    /// <summary>
    /// Sem dossiê vigente o ciclo não enfileira.
    /// </summary>
    [Fact]
    public async Task Handle_SemDossie_NaoDeveEnfileirar()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _committer.Commits.Should().BeEmpty();
        _runs.All.Should().BeEmpty();
    }

    /// <summary>
    /// Flag do estúdio desligada não enfileira nenhum kind e o ciclo segue.
    /// </summary>
    [Fact]
    public async Task Handle_FlagEstudioDesligada_NaoDeveEnfileirar()
    {
        await SeedDossierAsync(_workspaceId);
        _features.StudioEnabled = false;
        var handler = CreateHandler();

        var result = await handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _committer.Commits.Should().BeEmpty();
    }

    /// <summary>
    /// Flag do kind desligada pula só aquele kind.
    /// </summary>
    [Fact]
    public async Task Handle_FlagGeoDesligada_DeveEnfileirarSomenteSeo()
    {
        await SeedDossierAsync(_workspaceId);
        _features.DisabledKinds.Add(AgentKind.Geo);
        var handler = CreateHandler();

        var result = await handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _committer.Commits.Should().ContainSingle(item => item.Run.Kind == AgentKind.Seo);
        _committer.Commits.Should().NotContain(item => item.Run.Kind == AgentKind.Geo);
    }

    /// <summary>
    /// Segundo tick no mesmo mês UTC com corrida Succeeded não abre segunda linha nem outbox.
    /// </summary>
    [Fact]
    public async Task Handle_SegundoTickComSucceeded_NaoDeveAbrirSegundaLinha()
    {
        await SeedDossierAsync(_workspaceId);
        var handler = CreateHandler();
        (await handler.Handle(ValidCommand(), CancellationToken.None)).IsSuccess.Should().BeTrue();
        foreach (var run in _runs.All)
        {
            run.MarkRunning().IsSuccess.Should().BeTrue();
            run.Complete().IsSuccess.Should().BeTrue();
        }

        var second = await handler.Handle(ValidCommand(), CancellationToken.None);

        second.IsSuccess.Should().BeTrue();
        _committer.Commits.Should().HaveCount(2);
        _runs.All.Should().HaveCount(2);
    }

    /// <summary>
    /// Segundo tick com corrida ainda Queued não abre segunda linha.
    /// </summary>
    [Fact]
    public async Task Handle_SegundoTickComRunInProgress_NaoDeveAbrirSegundaLinha()
    {
        await SeedDossierAsync(_workspaceId);
        var handler = CreateHandler();
        (await handler.Handle(ValidCommand(), CancellationToken.None)).IsSuccess.Should().BeTrue();

        var second = await handler.Handle(ValidCommand(), CancellationToken.None);

        second.IsSuccess.Should().BeTrue();
        _committer.Commits.Should().HaveCount(2);
        _runs.All.Should().HaveCount(2);
        _runs.All.Should().OnlyContain(run => run.Status == AgentRunStatus.Queued);
    }

    /// <summary>
    /// Corrida Failed no mês pode nascer tentativa nova no tick seguinte.
    /// </summary>
    [Fact]
    public async Task Handle_QuandoFailedNoMes_DeveAbrirNovaTentativa()
    {
        await SeedDossierAsync(_workspaceId);
        var handler = CreateHandler();
        (await handler.Handle(ValidCommand(), CancellationToken.None)).IsSuccess.Should().BeTrue();
        foreach (var run in _runs.All.ToList())
        {
            run.MarkRunning().IsSuccess.Should().BeTrue();
            run.Fail(Error.Failure("Agents.ProposalInvalid", "O payload da proposta veio vazio.")).IsSuccess.Should().BeTrue();
        }

        var second = await handler.Handle(ValidCommand(), CancellationToken.None);

        second.IsSuccess.Should().BeTrue();
        _committer.Commits.Should().HaveCount(4);
        _runs.All.Should().HaveCount(4);
        _runs.All.Where(run => run.Kind == AgentKind.Seo).Should().Contain(run => run.Attempt == 2);
        _runs.All.Where(run => run.Kind == AgentKind.Geo).Should().Contain(run => run.Attempt == 2);
    }

    /// <summary>
    /// A agenda nunca enfileira o estrategista.
    /// </summary>
    [Fact]
    public async Task Handle_NuncaDeveEnfileirarStrategist()
    {
        await SeedDossierAsync(_workspaceId);
        var handler = CreateHandler();

        await handler.Handle(ValidCommand(), CancellationToken.None);

        _runs.All.Should().OnlyContain(run => run.Kind == AgentKind.Seo || run.Kind == AgentKind.Geo);
        _committer.Commits.Should().NotContain(item => item.Run.Kind == AgentKind.Strategist);
    }

    /// <summary>
    /// Cota estourada pula aquele kind e o ciclo segue para o outro.
    /// </summary>
    [Fact]
    public async Task Handle_CotaEstourada_DevePularKindESeguir()
    {
        await SeedDossierAsync(_workspaceId);
        var handler = CreateHandler();
        var command = ValidCommand() with { MonthlySiteCrawls = 1 };

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _committer.Commits.Should().ContainSingle();
        _committer.Commits[0].Run.Kind.Should().Be(AgentKind.Seo);
    }

    /// <summary>
    /// O comando não chama crawler nem monta relatório; a outbox nasce no enqueue.
    /// </summary>
    [Fact]
    public async Task Handle_NaoDeveChamarCrawlerNemBuildReport()
    {
        await SeedDossierAsync(_workspaceId);
        var handler = CreateHandler();

        await handler.Handle(ValidCommand(), CancellationToken.None);

        await _sender.DidNotReceive().SendAsync(Arg.Any<BuildSeoReportCommand>(), Arg.Any<CancellationToken>());
        await _sender.DidNotReceive().SendAsync(Arg.Any<BuildGeoReportCommand>(), Arg.Any<CancellationToken>());
        await _sender.DidNotReceive().SendAsync(Arg.Any<ExecuteAgentRunCommand>(), Arg.Any<CancellationToken>());
        _committer.Commits.Should().HaveCount(2);
        _committer.Commits.Should().OnlyContain(item => item.Message.TenantId == _tenantId);
    }

    private ScheduleMonthlySiteAuditsCommandHandler CreateHandler()
    {
        var enqueue = new AgentRunEnqueueService(
            _dossiers,
            _runs,
            _handoffs,
            _committer,
            _ledger,
            _tenants,
            _messaging,
            _sender,
            _clock,
            _features);
        return new ScheduleMonthlySiteAuditsCommandHandler(_dossiers, enqueue, _clock);
    }

    private static ScheduleMonthlySiteAuditsCommand ValidCommand() =>
        new(1_000_000, 200, 1_800, 100);

    private string ExpectedKey(AgentKind kind, string hash)
    {
        var key = AgentRunIdempotencyKey.Create(_workspaceId, kind, hash);
        key.IsSuccess.Should().BeTrue();
        return key.Value;
    }

    private async Task SeedDossierAsync(Guid workspaceId)
    {
        var created = ClientDossier.Create(
            workspaceId,
            "https://cliente.example/oferta",
            "Consultoria de tráfego pago",
            "Agências de médio porte no Brasil",
            5000m,
            [AcquisitionChannel.MetaAds],
            "Brasil",
            "São Paulo",
            null,
            null,
            null);
        created.IsSuccess.Should().BeTrue();
        await _dossiers.AddAsync(created.Value, CancellationToken.None);
    }

    private sealed class RecordingCommitter : IAgentRunEnqueueCommitter
    {
        private readonly InMemoryAgentRunRepository _runs;

        public RecordingCommitter(InMemoryAgentRunRepository runs) => _runs = runs;

        public List<(AgentRun Run, IntegrationOutboxMessage Message, IReadOnlyList<AgentUsageReservation> Reservations)> Commits { get; } = [];

        /// <inheritdoc />
        public async Task<Result> CommitQueuedAsync(
            AgentRun run,
            IntegrationOutboxMessage outboxMessage,
            IReadOnlyList<AgentUsageReservation> reservations,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Commits.Add((run, outboxMessage, reservations));
            await _runs.AddAsync(run, cancellationToken);
            return Result.Success();
        }
    }

    private sealed class InMemoryAgentRunRepository : IAgentRunRepository
    {
        private readonly List<AgentRun> _items = [];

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
            cancellationToken.ThrowIfCancellationRequested();
            var latest = _items
                .Where(run => run.WorkspaceId == workspaceId && run.Kind == kind && run.IdempotencyKey == idempotencyKey)
                .OrderByDescending(run => run.Attempt)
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

        /// <inheritdoc />
        public Task<ClientDossier?> GetCurrentByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default)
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
                .GroupBy(item => item.WorkspaceId)
                .Select(group => group.OrderByDescending(item => item.Version).First())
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
        /// <inheritdoc />
        public Task<AgentHandoff?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<AgentHandoff?>(null);

        /// <inheritdoc />
        public Task<AgentHandoff?> GetCurrentByWorkspaceAndDestinationAsync(
            Guid workspaceId,
            AgentKind destinationKind,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<AgentHandoff?>(null);

        /// <inheritdoc />
        public Task<IReadOnlyList<AgentHandoff>> ListCurrentByWorkspaceAsync(
            Guid workspaceId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AgentHandoff>>([]);

        /// <inheritdoc />
        public Task<IReadOnlyList<AgentHandoff>> ListByWorkspaceAsync(
            Guid workspaceId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AgentHandoff>>([]);

        /// <inheritdoc />
        public Task AddAsync(AgentHandoff handoff, CancellationToken cancellationToken = default) => Task.CompletedTask;

        /// <inheritdoc />
        public Task UpdateAsync(AgentHandoff handoff, CancellationToken cancellationToken = default) => Task.CompletedTask;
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
