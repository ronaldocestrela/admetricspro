using SocialPublishing.Application.Abstractions;

namespace SocialPublishing.Application.Planning;

/// <summary>
/// Política padrão que mantém o planner determinístico quando o host não registra rollout do agente.
/// </summary>
public sealed class DisabledEditorialPlanningAgentPolicy : IEditorialPlanningAgentPolicy
{
    /// <inheritdoc />
    public Task<bool> IsAgentEnabledAsync(Guid tenantId, CancellationToken cancellationToken = default) =>
        Task.FromResult(false);
}