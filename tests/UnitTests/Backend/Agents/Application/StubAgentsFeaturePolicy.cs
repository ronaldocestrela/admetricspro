using Agents.Application.Abstractions;
using Agents.Domain.Runs;

namespace UnitTests.Backend.Agents.Application;

/// <summary>
/// Política de teste com flags ligadas por padrão, para não regressar as fases 3 a 6.1.
/// </summary>
internal sealed class StubAgentsFeaturePolicy : IAgentsFeaturePolicy
{
    /// <summary>
    /// Quando falso, <see cref="IsRunEnabledAsync"/> recusa qualquer kind.
    /// </summary>
    public bool StudioEnabled { get; set; } = true;

    /// <summary>
    /// Kinds cuja flag própria está desligada.
    /// </summary>
    public HashSet<AgentKind> DisabledKinds { get; } = [];

    /// <summary>
    /// Quando verdadeiro, o dispatch está congelado.
    /// </summary>
    public bool DispatchKilled { get; set; }

    /// <summary>
    /// Quando verdadeiro, a escrita paga está congelada.
    /// </summary>
    public bool PaidMutationsKilled { get; set; }

    /// <summary>
    /// Quando verdadeiro, o auto-apply está ligado.
    /// </summary>
    public bool AutoApplyEnabled { get; set; }

    /// <inheritdoc />
    public Task<bool> IsRunEnabledAsync(Guid tenantId, AgentKind kind, CancellationToken cancellationToken = default) =>
        Task.FromResult(StudioEnabled && !DisabledKinds.Contains(kind));

    /// <inheritdoc />
    public Task<bool> IsDispatchKilledAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(DispatchKilled);

    /// <inheritdoc />
    public Task<bool> IsPaidMutationsKilledAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(PaidMutationsKilled);

    /// <inheritdoc />
    public Task<bool> IsAutoApplyEnabledAsync(Guid tenantId, CancellationToken cancellationToken = default) =>
        Task.FromResult(AutoApplyEnabled);
}
