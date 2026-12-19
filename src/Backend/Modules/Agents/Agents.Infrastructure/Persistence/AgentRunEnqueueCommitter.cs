using Agents.Application.Abstractions;
using Agents.Domain.Runs;
using BuildingBlocks.Domain.Messaging;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Infrastructure.Persistence;

/// <summary>
/// Grava a execução e a outbox compartilhada no <see cref="AgentsDbContext"/> em um único commit.
/// </summary>
public sealed class AgentRunEnqueueCommitter : IAgentRunEnqueueCommitter
{
    private readonly AgentsDbContextAccessor _contextAccessor;
    private readonly IAgentsUnitOfWork _unitOfWork;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AgentRunEnqueueCommitter"/>.
    /// </summary>
    /// <param name="contextAccessor">Acessor scoped do contexto agents.</param>
    /// <param name="unitOfWork">Unidade de trabalho que chama <c>SaveChanges</c>.</param>
    public AgentRunEnqueueCommitter(AgentsDbContextAccessor contextAccessor, IAgentsUnitOfWork unitOfWork)
    {
        _contextAccessor = contextAccessor ?? throw new ArgumentNullException(nameof(contextAccessor));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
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
        await _unitOfWork.CommitAsync(cancellationToken);
        return Result.Success();
    }
}
