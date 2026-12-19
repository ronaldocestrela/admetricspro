using Agents.Application.Abstractions;
using Agents.Domain;
using Agents.Domain.Runs;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Runs.Commands.ExecuteAgentRun;

/// <summary>
/// Marca a corrida em andamento, chama o executor da fase e conclui com sucesso ou falha.
/// </summary>
public sealed class ExecuteAgentRunCommandHandler : ICommandHandler<ExecuteAgentRunCommand>
{
    private readonly IAgentRunRepository _runs;
    private readonly IAgentsUnitOfWork _unitOfWork;
    private readonly IAgentRunExecutor _executor;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="ExecuteAgentRunCommandHandler"/>.
    /// </summary>
    /// <param name="runs">Repositório das execuções.</param>
    /// <param name="unitOfWork">Commit do schema agents.</param>
    /// <param name="executor">Porta do agente desta fase.</param>
    public ExecuteAgentRunCommandHandler(
        IAgentRunRepository runs,
        IAgentsUnitOfWork unitOfWork,
        IAgentRunExecutor executor)
    {
        _runs = runs ?? throw new ArgumentNullException(nameof(runs));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));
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
                return execution;
            }

            var failed = run.Fail(execution.Error);
            if (failed.IsFailure)
            {
                return failed;
            }

            await _runs.UpdateAsync(run, cancellationToken);
            await _unitOfWork.CommitAsync(cancellationToken);
            return execution;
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
}
