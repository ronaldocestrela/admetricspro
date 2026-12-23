using Agents.Domain.Usage;

namespace Agents.Application.Abstractions;

/// <summary>
/// Persistência do ledger mensal de uso dos agentes no schema <c>agents</c>.
/// </summary>
public interface IAgentUsageLedgerRepository
{
    /// <summary>
    /// Obtém ou abre a linha do mês para a classe.
    /// </summary>
    /// <param name="year">Ano UTC.</param>
    /// <param name="month">Mês UTC.</param>
    /// <param name="usageClass">Classe de uso.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Linha rastreada do período.</returns>
    Task<AgentUsageMonth> GetOrCreateMonthAsync(
        int year,
        int month,
        AgentUsageClass usageClass,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Inclui uma reserva nova.
    /// </summary>
    /// <param name="reservation">Reserva held.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    Task AddReservationAsync(AgentUsageReservation reservation, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista as reservas da corrida.
    /// </summary>
    /// <param name="runId">Identificador da execução.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Reservas da corrida.</returns>
    Task<IReadOnlyList<AgentUsageReservation>> ListByRunIdAsync(
        Guid runId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Marca a linha do mês como alterada.
    /// </summary>
    /// <param name="month">Linha já rastreada ou conhecida.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    Task UpdateMonthAsync(AgentUsageMonth month, CancellationToken cancellationToken = default);

    /// <summary>
    /// Marca a reserva como alterada.
    /// </summary>
    /// <param name="reservation">Reserva já rastreada ou conhecida.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    Task UpdateReservationAsync(AgentUsageReservation reservation, CancellationToken cancellationToken = default);
}
