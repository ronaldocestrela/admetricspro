using Agents.Application.Abstractions;
using Agents.Domain;
using Agents.Domain.Runs;
using BuildingBlocks.Domain.Messaging;
using BuildingBlocks.Domain.Primitives;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Agents.Infrastructure.Persistence;

/// <summary>
/// Grava a execução e a outbox compartilhada no <see cref="AgentsDbContext"/> em um único commit.
/// </summary>
public sealed class AgentRunEnqueueCommitter : IAgentRunEnqueueCommitter
{
    /// <summary>
    /// Nome do índice único filtrado que impede duas corridas ativas da mesma chave.
    /// </summary>
    public const string ActiveKeyIndexName = "IX_AgentRuns_Workspace_Kind_Key_Active";

    private readonly AgentsDbContextAccessor _contextAccessor;
    private readonly IAgentsUnitOfWork _unitOfWork;
    private readonly IAgentRunRepository _runs;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AgentRunEnqueueCommitter"/>.
    /// </summary>
    /// <param name="contextAccessor">Acessor scoped do contexto agents.</param>
    /// <param name="unitOfWork">Unidade de trabalho que chama <c>SaveChanges</c>.</param>
    /// <param name="runs">Repositório usado para reler a corrida ativa depois de um conflito de unicidade.</param>
    public AgentRunEnqueueCommitter(
        AgentsDbContextAccessor contextAccessor,
        IAgentsUnitOfWork unitOfWork,
        IAgentRunRepository runs)
    {
        _contextAccessor = contextAccessor ?? throw new ArgumentNullException(nameof(contextAccessor));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _runs = runs ?? throw new ArgumentNullException(nameof(runs));
    }

    /// <inheritdoc />
    public async Task<Result> CommitQueuedAsync(
        AgentRun run,
        IntegrationOutboxMessage outboxMessage,
        CancellationToken cancellationToken = default)
    {
        var contextResult = await _contextAccessor.GetDbContextAsync(cancellationToken);
        if (contextResult.IsFailure)
        {
            return Result.Failure(contextResult.Error);
        }

        var context = contextResult.Value;
        await context.AgentRuns.AddAsync(run, cancellationToken);
        await context.IntegrationOutboxMessages.AddAsync(outboxMessage, cancellationToken);

        try
        {
            await _unitOfWork.CommitAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateException exception) when (IsActiveKeyConflict(exception))
        {
            Detach(context, run, outboxMessage);
            var latest = await _runs.GetLatestByIdempotencyKeyAsync(
                run.WorkspaceId,
                run.Kind,
                run.IdempotencyKey,
                cancellationToken);
            if (latest is { Status: AgentRunStatus.Queued or AgentRunStatus.Running })
            {
                return Result.Failure(AgentsErrors.RunInProgress(latest.Id));
            }

            return Result.Failure(AgentsErrors.RunEnqueueFailed);
        }
    }

    private static bool IsActiveKeyConflict(DbUpdateException exception)
    {
        for (var inner = exception.InnerException; inner is not null; inner = inner.InnerException)
        {
            if (inner is SqlException sqlException
                && (sqlException.Number is 2601 or 2627)
                && sqlException.Message.Contains(ActiveKeyIndexName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (inner.Message.Contains(ActiveKeyIndexName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return exception.Message.Contains(ActiveKeyIndexName, StringComparison.OrdinalIgnoreCase);
    }

    private static void Detach(AgentsDbContext context, AgentRun run, IntegrationOutboxMessage outboxMessage)
    {
        context.Entry(run).State = EntityState.Detached;
        context.Entry(outboxMessage).State = EntityState.Detached;
    }
}
