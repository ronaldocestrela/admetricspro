using Agents.Application.Abstractions;
using Agents.Domain;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;
using Agents.Domain.Usage;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Runs.Commands.ExecuteAgentRun;

/// <summary>
/// Marca a corrida em andamento, chama o executor, aplica o gate e materializa a proposta pendente.
/// Liquida ou libera a reserva de cota conforme o provedor tenha sido chamado.
/// Falha posterior ao executor chama <see cref="IAgentRunExecutor.CompensateAsync"/> antes de marcar a corrida como falha.
/// </summary>
public sealed class ExecuteAgentRunCommandHandler : ICommandHandler<ExecuteAgentRunCommand>
{
    private readonly IAgentRunRepository _runs;
    private readonly IAgentProposalRepository _proposals;
    private readonly IAgentsUnitOfWork _unitOfWork;
    private readonly IAgentRunExecutor _executor;
    private readonly IProposalGateRegistry _gates;
    private readonly IAgentUsageLedgerRepository _ledger;
    private readonly IAgentsFeaturePolicy _features;
    private readonly ITenantContextAccessor _tenants;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="ExecuteAgentRunCommandHandler"/>.
    /// </summary>
    /// <param name="runs">Repositório das execuções.</param>
    /// <param name="proposals">Repositório das propostas.</param>
    /// <param name="unitOfWork">Commit do schema agents.</param>
    /// <param name="executor">Porta do agente desta fase.</param>
    /// <param name="gates">Registro dos gates por <see cref="AgentKind"/>.</param>
    /// <param name="ledger">Ledger mensal de uso.</param>
    /// <param name="features">Política de flags e kill switch de dispatch.</param>
    /// <param name="tenants">Tenant do escopo, usado na avaliação das flags.</param>
    public ExecuteAgentRunCommandHandler(
        IAgentRunRepository runs,
        IAgentProposalRepository proposals,
        IAgentsUnitOfWork unitOfWork,
        IAgentRunExecutor executor,
        IProposalGateRegistry gates,
        IAgentUsageLedgerRepository ledger,
        IAgentsFeaturePolicy features,
        ITenantContextAccessor tenants)
    {
        _runs = runs ?? throw new ArgumentNullException(nameof(runs));
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));
        _gates = gates ?? throw new ArgumentNullException(nameof(gates));
        _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
        _features = features ?? throw new ArgumentNullException(nameof(features));
        _tenants = tenants ?? throw new ArgumentNullException(nameof(tenants));
    }

    /// <inheritdoc />
    public async Task<Result> Handle(ExecuteAgentRunCommand request, CancellationToken cancellationToken)
    {
        var run = await _runs.GetByIdAsync(request.RunId, cancellationToken);
        if (run is null)
        {
            return Result.Failure(AgentsErrors.RunNotFound);
        }

        if (run.Status is AgentRunStatus.Succeeded or AgentRunStatus.Failed)
        {
            return Result.Success();
        }

        if (run.Status == AgentRunStatus.Queued)
        {
            var running = run.MarkRunning();
            if (running.IsFailure)
            {
                return running;
            }

            await _runs.UpdateAsync(run, cancellationToken);
            await _unitOfWork.CommitAsync(cancellationToken);
        }

        var tenantId = _tenants.TenantContext?.TenantId;
        if (tenantId is Guid resolvedTenant
            && resolvedTenant != Guid.Empty
            && !await _features.IsRunEnabledAsync(resolvedTenant, run.Kind, cancellationToken))
        {
            await SettleOrReleaseAsync(run.Id, providerCalled: false, AgentUsageReport.Zero, cancellationToken);
            return await FailRunAsync(run, AgentsErrors.AgentDisabled, cancellationToken);
        }

        if (await _features.IsDispatchKilledAsync(cancellationToken))
        {
            await SettleOrReleaseAsync(run.Id, providerCalled: false, AgentUsageReport.Zero, cancellationToken);
            return await FailRunAsync(run, AgentsErrors.DispatchKilled, cancellationToken);
        }

        var execution = await _executor.ExecuteAsync(run, cancellationToken);
        if (execution.Payload.IsFailure)
        {
            if (execution.Payload.Error is ITransientIntegrationFailure)
            {
                return Result.Failure(execution.Payload.Error);
            }

            await ApplyUsageAsync(run.Id, execution, cancellationToken);
            return await FailRunAsync(run, execution.Payload.Error, cancellationToken, compensate: true);
        }

        var gate = _gates.Resolve(run.Kind);
        if (gate.IsFailure)
        {
            await SettleOrReleaseAsync(run.Id, execution.ProviderCalled, execution.Usage, cancellationToken);
            return await FailRunAsync(run, AgentsErrors.ProposalInvalid, cancellationToken, compensate: true);
        }

        var document = await gate.Value.EvaluateAsync(execution.Payload.Value, cancellationToken);
        if (document.IsFailure)
        {
            await SettleOrReleaseAsync(run.Id, providerCalled: true, execution.Usage, cancellationToken);
            return await FailRunAsync(run, AgentsErrors.ProposalInvalid, cancellationToken, compensate: true);
        }

        var existing = await _proposals.GetByRunIdAsync(run.Id, cancellationToken);
        if (existing is null)
        {
            var created = AgentProposal.Create(run.WorkspaceId, run.Kind, run.Id, document.Value.PayloadJson);
            if (created.IsFailure)
            {
                await SettleOrReleaseAsync(run.Id, execution.ProviderCalled, execution.Usage, cancellationToken);
                return await FailRunAsync(run, created.Error, cancellationToken, compensate: true);
            }

            await _proposals.AddAsync(created.Value, cancellationToken);
        }

        var completed = run.Complete();
        if (completed.IsFailure)
        {
            return completed;
        }

        await SettleOrReleaseAsync(run.Id, providerCalled: true, execution.Usage, cancellationToken);
        await _runs.UpdateAsync(run, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);
        return Result.Success();
    }

    private async Task ApplyUsageAsync(
        Guid runId,
        AgentRunExecutionOutcome execution,
        CancellationToken cancellationToken)
    {
        await SettleOrReleaseAsync(runId, execution.ProviderCalled, execution.Usage, cancellationToken);
    }

    private async Task SettleOrReleaseAsync(
        Guid runId,
        bool providerCalled,
        AgentUsageReport usage,
        CancellationToken cancellationToken)
    {
        var reservations = await _ledger.ListByRunIdAsync(runId, cancellationToken);
        if (reservations.Count == 0)
        {
            return;
        }

        var first = reservations[0];
        var ledger = AgentUsageLedger.Open(first.PeriodYear, first.PeriodMonth);
        foreach (var reservation in reservations)
        {
            var month = await _ledger.GetOrCreateMonthAsync(
                reservation.PeriodYear,
                reservation.PeriodMonth,
                reservation.Class,
                cancellationToken);
            ledger.Attach(month);
            ledger.Attach(reservation);
        }

        foreach (var reservation in reservations.Where(item => item.Status == AgentUsageReservationStatus.Held))
        {
            if (providerCalled)
            {
                ledger.Settle(runId, reservation.Class, usage.For(reservation.Class));
            }
            else
            {
                ledger.Release(runId, reservation.Class);
            }

            await _ledger.UpdateReservationAsync(reservation, cancellationToken);
            await _ledger.UpdateMonthAsync(ledger.MonthOf(reservation.Class), cancellationToken);
        }
    }

    private async Task<Result> FailRunAsync(
        AgentRun run,
        Error error,
        CancellationToken cancellationToken,
        bool compensate = false)
    {
        if (compensate)
        {
            await _executor.CompensateAsync(run, cancellationToken);
        }

        var failed = run.Fail(error);
        if (failed.IsFailure)
        {
            return failed;
        }

        await _runs.UpdateAsync(run, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);
        return Result.Failure(error);
    }
}
