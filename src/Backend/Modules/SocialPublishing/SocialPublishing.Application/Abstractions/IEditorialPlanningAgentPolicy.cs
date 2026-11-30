namespace SocialPublishing.Application.Abstractions;

/// <summary>
/// Política que indica se o agente de planejamento editorial está habilitado para o tenant.
/// </summary>
public interface IEditorialPlanningAgentPolicy
{
    /// <summary>
    /// Avalia se o agente pode ser invocado para o tenant informado.
    /// </summary>
    /// <param name="tenantId">Identificador do tenant.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><c>true</c> quando o agente deve ser usado; caso contrário, o planner determinístico.</returns>
    Task<bool> IsAgentEnabledAsync(Guid tenantId, CancellationToken cancellationToken = default);
}