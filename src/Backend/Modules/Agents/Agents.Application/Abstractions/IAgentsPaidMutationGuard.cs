using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Abstractions;

/// <summary>
/// Recusa escrita em Integrations quando o kill switch de mutações pagas está armado.
/// </summary>
public interface IAgentsPaidMutationGuard
{
    /// <summary>
    /// Avalia o kill switch antes de qualquer comando de escrita em Integrations.
    /// </summary>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Sucesso quando a escrita pode seguir, ou <c>Agents.PaidMutationsKilled</c>.</returns>
    Task<Result> EnsureAllowedAsync(CancellationToken cancellationToken = default);
}
