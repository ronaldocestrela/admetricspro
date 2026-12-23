using Agents.Domain.Runs;

namespace Agents.Application.Abstractions;

/// <summary>
/// Política de flags e kill switches da plataforma de agentes, resolvida pelo host.
/// </summary>
public interface IAgentsFeaturePolicy
{
    /// <summary>
    /// Indica se o estúdio e a flag do kind estão ligados para o tenant.
    /// </summary>
    /// <param name="tenantId">Identificador do tenant.</param>
    /// <param name="kind">Kind da corrida nova.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><c>true</c> quando a corrida nova pode ser enfileirada.</returns>
    Task<bool> IsRunEnabledAsync(Guid tenantId, AgentKind kind, CancellationToken cancellationToken = default);

    /// <summary>
    /// Indica se o kill switch de dispatch dos agentes está armado.
    /// </summary>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><c>true</c> quando o dispatch deve falhar a corrida sem chamar o executor.</returns>
    Task<bool> IsDispatchKilledAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Indica se o kill switch de escrita em mídia paga está armado.
    /// </summary>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><c>true</c> quando comandos de escrita em Integrations devem ser recusados.</returns>
    Task<bool> IsPaidMutationsKilledAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Indica se a flag <c>agents.paid.auto-apply</c> está ligada para o tenant.
    /// Não bloqueia o enqueue de kinds pagos.
    /// </summary>
    /// <param name="tenantId">Identificador do tenant.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><c>true</c> quando o auto-apply pode ser considerado pelo roadmap de mídia paga.</returns>
    Task<bool> IsAutoApplyEnabledAsync(Guid tenantId, CancellationToken cancellationToken = default);
}
