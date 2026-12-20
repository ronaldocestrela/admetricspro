using Agents.Application.Abstractions;
using Agents.Domain;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Runs.Commands.ExecuteAgentRun;

/// <summary>
/// Marca a corrida em andamento, chama o executor, aplica o gate e materializa a proposta pendente.
/// </summary>
public sealed class ExecuteAgentRunCommandHandler : ICommandHandler<ExecuteAgentRunCommand>
{
    private readonly IAgentRunRepository _runs;
    private readonly IAgentProposalRepository _proposals;
    private readonly IAgentsUnitOfWork _unitOfWork;
    private readonly IAgentRunExecutor _executor;
    private readonly IProposalGateRegistry _gates;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="ExecuteAgentRunCommandHandler"/>.
    /// </summary>
    /// <param name="runs">Repositório das execuções.</param>
    /// <param name="proposals">Repositório das propostas.</param>
    /// <param name="unitOfWork">Commit do schema agents.</param>
    /// <param name="executor">Porta do agente desta fase.</param>
    /// <param name="gates">Registro dos gates por <see cref="AgentKind"/>.</param>
    public ExecuteAgentRunCommandHandler(
        IAgentRunRepository runs,
        IAgentProposalRepository proposals,
        IAgentsUnitOfWork unitOfWork,
        IAgentRunExecutor executor,
        IProposalGateRegistry gates)
    {
        _runs = runs ?? throw new ArgumentNullException(nameof(runs));
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));
        _gates = gates ?? throw new ArgumentNullException(nameof(gates));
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

        var execution = await _executor.ExecuteAsync(run, cancellationToken);
        if (execution.IsFailure)
        {
            if (execution.Error is ITransientIntegrationFailure)
            {
                return Result.Failure(execution.Error);
            }

            return await FailRunAsync(run, execution.Error, cancellationToken);
        }

        var gate = _gates.Resolve(run.Kind);
        if (gate.IsFailure)
        {
            return await FailRunAsync(run, AgentsErrors.ProposalInvalid, cancellationToken);
        }

        var document = gate.Value.Evaluate(execution.Value);
        if (document.IsFailure)
        {
            return await FailRunAsync(run, AgentsErrors.ProposalInvalid, cancellationToken);
        }

        var existing = await _proposals.GetByRunIdAsync(run.Id, cancellationToken);
        if (existing is null)
        {
            var created = AgentProposal.Create(run.WorkspaceId, run.Kind, run.Id, document.Value.PayloadJson);
            if (created.IsFailure)
            {
                return await FailRunAsync(run, created.Error, cancellationToken);
            }

            await _proposals.AddAsync(created.Value, cancellationToken);
        }

        var completed = run.Complete();
        if (completed.IsFailure)
        {
            return completed;
        }

        await _runs.UpdateAsync(run, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);
        return Result.Success();
    }

    private async Task<Result> FailRunAsync(AgentRun run, Error error, CancellationToken cancellationToken)
    {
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
