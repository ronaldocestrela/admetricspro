using Agents.Application.Abstractions;
using Agents.Application.Messaging;
using Agents.Application.Runs.Commands.EnqueueAgentRun;
using Agents.Application.Runs.Commands.ExecuteAgentRun;
using Agents.Application.Runs.DTOs;
using Agents.Domain;
using Agents.Domain.Handoffs;
using Agents.Domain.Runs;
using Agents.Domain.Usage;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Runs;

/// <summary>
/// Enfileira uma execução quando há dossiê vigente, ou devolve a corrida já ativa ou sucedida da mesma chave.
/// Reserva a cota pessimista antes da outbox. Replay de sucesso não consome de novo.
/// </summary>
public sealed class AgentRunEnqueueService : IAgentRunEnqueueService
{
    private readonly IClientDossierRepository _dossiers;
    private readonly IAgentRunRepository _runs;
    private readonly IAgentHandoffRepository _handoffs;
    private readonly IAgentRunEnqueueCommitter _committer;
    private readonly IAgentUsageLedgerRepository _ledger;
    private readonly ITenantContextAccessor _tenants;
    private readonly IMessagingFeatureGate _messaging;
    private readonly ICommandBus _sender;
    private readonly TimeProvider _clock;
    private readonly IAgentsFeaturePolicy _features;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AgentRunEnqueueService"/>.
    /// </summary>
    /// <param name="dossiers">Repositório do dossiê vigente.</param>
    /// <param name="runs">Repositório das execuções.</param>
    /// <param name="handoffs">Repositório dos handoffs vigentes, exigido no social e no pago.</param>
    /// <param name="committer">Commit conjunto da corrida, da outbox e das reservas.</param>
    /// <param name="ledger">Ledger mensal de uso.</param>
    /// <param name="tenants">Tenant do escopo, exigido só quando uma linha nova vai para a outbox.</param>
    /// <param name="messaging">Indica se o broker está ligado. Desligado, a corrida nova executa no processo depois do commit.</param>
    /// <param name="sender">Mediador usado só no ramo in-process, depois do commit.</param>
    /// <param name="clock">Relógio UTC do período civil do ledger.</param>
    /// <param name="features">Política de flags do estúdio e do kind, resolvida pelo host.</param>
    public AgentRunEnqueueService(
        IClientDossierRepository dossiers,
        IAgentRunRepository runs,
        IAgentHandoffRepository handoffs,
        IAgentRunEnqueueCommitter committer,
        IAgentUsageLedgerRepository ledger,
        ITenantContextAccessor tenants,
        IMessagingFeatureGate messaging,
        ICommandBus sender,
        TimeProvider clock,
        IAgentsFeaturePolicy features)
    {
        _dossiers = dossiers ?? throw new ArgumentNullException(nameof(dossiers));
        _runs = runs ?? throw new ArgumentNullException(nameof(runs));
        _handoffs = handoffs ?? throw new ArgumentNullException(nameof(handoffs));
        _committer = committer ?? throw new ArgumentNullException(nameof(committer));
        _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
        _tenants = tenants ?? throw new ArgumentNullException(nameof(tenants));
        _messaging = messaging ?? throw new ArgumentNullException(nameof(messaging));
        _sender = sender ?? throw new ArgumentNullException(nameof(sender));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _features = features ?? throw new ArgumentNullException(nameof(features));
    }

    /// <inheritdoc />
    public async Task<Result<EnqueueAgentRunDto>> EnqueueAsync(
        EnqueueAgentRunCommand request,
        CancellationToken cancellationToken = default)
    {
        if (request.WorkspaceId == Guid.Empty)
        {
            return Result<EnqueueAgentRunDto>.Failure(AgentsErrors.WorkspaceRequired);
        }

        var keyResult = AgentRunIdempotencyKey.Create(request.WorkspaceId, request.Kind, request.InputHash);
        if (keyResult.IsFailure)
        {
            return Result<EnqueueAgentRunDto>.Failure(keyResult.Error);
        }

        var latest = await _runs.GetLatestByIdempotencyKeyAsync(
            request.WorkspaceId,
            request.Kind,
            keyResult.Value,
            cancellationToken);

        if (latest is { Status: AgentRunStatus.Queued or AgentRunStatus.Running })
        {
            return Result<EnqueueAgentRunDto>.Failure(AgentsErrors.RunInProgress(latest.Id));
        }

        if (latest is { Status: AgentRunStatus.Succeeded })
        {
            return Result<EnqueueAgentRunDto>.Success(ToDto(latest));
        }

        var tenantId = _tenants.TenantContext?.TenantId;
        if (tenantId is null || tenantId.Value == Guid.Empty)
        {
            return Result<EnqueueAgentRunDto>.Failure(MessagingErrors.TenantRequired);
        }

        if (!await _features.IsRunEnabledAsync(tenantId.Value, request.Kind, cancellationToken))
        {
            return Result<EnqueueAgentRunDto>.Failure(AgentsErrors.AgentDisabled);
        }

        var dossier = await _dossiers.GetCurrentByWorkspaceAsync(request.WorkspaceId, cancellationToken);
        if (dossier is null)
        {
            return Result<EnqueueAgentRunDto>.Failure(AgentsErrors.DossierNotFound);
        }

        if (StrategyHandoffEligibility.RequiresCurrentHandoff(request.Kind))
        {
            var handoff = await _handoffs.GetCurrentByWorkspaceAndDestinationAsync(
                request.WorkspaceId,
                request.Kind,
                cancellationToken);
            if (handoff is null)
            {
                return Result<EnqueueAgentRunDto>.Failure(AgentsErrors.HandoffStale);
            }
        }

        var attempt = latest is null ? 1 : latest.Attempt + 1;
        var queued = AgentRun.Queue(
            request.WorkspaceId,
            request.Kind,
            keyResult.Value,
            request.CorrelationId,
            attempt);
        if (queued.IsFailure)
        {
            return Result<EnqueueAgentRunDto>.Failure(queued.Error);
        }

        var reserved = await ReserveAsync(queued.Value, request, cancellationToken);
        if (reserved.IsFailure)
        {
            return Result<EnqueueAgentRunDto>.Failure(reserved.Error);
        }

        var outbox = AgentRunRequestedOutboxFactory.Create(tenantId.Value, queued.Value, DateTime.UtcNow);
        if (outbox.IsFailure)
        {
            return Result<EnqueueAgentRunDto>.Failure(outbox.Error);
        }

        var committed = await _committer.CommitQueuedAsync(
            queued.Value,
            outbox.Value,
            reserved.Value,
            cancellationToken);
        if (committed.IsFailure)
        {
            var latestAfterConflict = await _runs.GetLatestByIdempotencyKeyAsync(
                request.WorkspaceId,
                request.Kind,
                keyResult.Value,
                cancellationToken);
            if (latestAfterConflict is { Status: AgentRunStatus.Queued or AgentRunStatus.Running })
            {
                return Result<EnqueueAgentRunDto>.Failure(AgentsErrors.RunInProgress(latestAfterConflict.Id));
            }

            if (latestAfterConflict is { Status: AgentRunStatus.Succeeded })
            {
                return Result<EnqueueAgentRunDto>.Success(ToDto(latestAfterConflict));
            }

            return Result<EnqueueAgentRunDto>.Failure(committed.Error);
        }

        if (_messaging.IsEnabled)
        {
            return Result<EnqueueAgentRunDto>.Success(ToDto(queued.Value));
        }

        var executed = await _sender.SendAsync(new ExecuteAgentRunCommand(queued.Value.Id), cancellationToken);
        if (executed.IsFailure)
        {
            return Result<EnqueueAgentRunDto>.Failure(executed.Error);
        }

        var refreshed = await _runs.GetByIdAsync(queued.Value.Id, cancellationToken);
        return Result<EnqueueAgentRunDto>.Success(ToDto(refreshed ?? queued.Value));
    }

    private async Task<Result<IReadOnlyList<AgentUsageReservation>>> ReserveAsync(
        AgentRun run,
        EnqueueAgentRunCommand request,
        CancellationToken cancellationToken)
    {
        var period = AgentUsagePeriod.FromUtc(_clock.GetUtcNow().UtcDateTime);
        var ceilings = new AgentUsageCeilings(
            request.MonthlyLanguageTokens,
            request.MonthlyImages,
            request.MonthlyVideoSeconds,
            request.MonthlySiteCrawls);
        var ledger = AgentUsageLedger.Open(period.Year, period.Month);
        var lines = AgentUsageReservationTable.For(run.Kind, request.ReservedImageUnits);

        foreach (var line in lines)
        {
            var month = await _ledger.GetOrCreateMonthAsync(
                period.Year,
                period.Month,
                line.Class,
                cancellationToken);
            ledger.Attach(month);
        }

        foreach (var line in lines)
        {
            if (ledger.Used(line.Class) + line.Units > ceilings.For(line.Class))
            {
                return Result<IReadOnlyList<AgentUsageReservation>>.Failure(AgentsErrors.QuotaExceeded);
            }
        }

        var reservations = new List<AgentUsageReservation>(lines.Count);
        foreach (var line in lines)
        {
            var reserved = ledger.Reserve(run.Id, line.Class, line.Units, ceilings);
            if (reserved.IsFailure)
            {
                return Result<IReadOnlyList<AgentUsageReservation>>.Failure(reserved.Error);
            }

            var reservation = ledger.Reservations.Last(item => item.RunId == run.Id && item.Class == line.Class);
            reservations.Add(reservation);
            await _ledger.AddReservationAsync(reservation, cancellationToken);
            await _ledger.UpdateMonthAsync(ledger.MonthOf(line.Class), cancellationToken);
        }

        return Result<IReadOnlyList<AgentUsageReservation>>.Success(reservations);
    }

    private static EnqueueAgentRunDto ToDto(AgentRun run) => new(run.Id, run.Status, run.Attempt);
}
