using Agents.Domain.Runs;
using Agents.Domain.Usage;
using BuildingBlocks.Domain.Messaging;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Abstractions;

/// <summary>
/// Persiste a execução enfileirada, a outbox e as reservas de cota no mesmo commit do <c>AgentsDbContext</c>.
/// </summary>
public interface IAgentRunEnqueueCommitter
{
    /// <summary>
    /// Adiciona a corrida, a outbox e as reservas e consolida uma única transação.
    /// </summary>
    /// <param name="run">Execução em <see cref="AgentRunStatus.Queued"/>.</param>
    /// <param name="outboxMessage">Linha de outbox pendente, sem segredo.</param>
    /// <param name="reservations">Reservas pessimistas da corrida.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Sucesso do commit, conflito de chave ativa, cota ou falha de persistência.</returns>
    Task<Result> CommitQueuedAsync(
        AgentRun run,
        IntegrationOutboxMessage outboxMessage,
        IReadOnlyList<AgentUsageReservation> reservations,
        CancellationToken cancellationToken = default);
}
