using Agents.Domain.Runs;
using BuildingBlocks.Domain.Messaging;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Abstractions;

/// <summary>
/// Persiste a execução enfileirada e a linha de outbox no mesmo commit do <c>AgentsDbContext</c>.
/// </summary>
public interface IAgentRunEnqueueCommitter
{
    /// <summary>
    /// Adiciona a corrida e a outbox e consolida uma única transação.
    /// </summary>
    /// <param name="run">Execução em <see cref="AgentRunStatus.Queued"/>.</param>
    /// <param name="outboxMessage">Linha de outbox pendente, sem segredo.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Sucesso do commit, <c>Agents.RunInProgress</c> se outra corrida ativa da mesma chave venceu a disputa, ou falha de persistência.</returns>
    Task<Result> CommitQueuedAsync(
        AgentRun run,
        IntegrationOutboxMessage outboxMessage,
        CancellationToken cancellationToken = default);
}
