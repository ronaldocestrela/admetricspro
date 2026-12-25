using Agents.Application.Abstractions;
using Agents.Domain.Runs;

namespace Agents.Application.Runs;

/// <summary>
/// Política padrão que mantém flags desligadas e kill switches desarmados quando o host não registra o catálogo Master.
/// </summary>
public sealed class DisabledAgentsFeaturePolicy : IAgentsFeaturePolicy
{
    /// <inheritdoc />
    public Task<bool> IsRunEnabledAsync(Guid tenantId, AgentKind kind, CancellationToken cancellationToken = default) =>
        Task.FromResult(false);

    /// <inheritdoc />
    public Task<bool> IsDispatchKilledAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(false);

    /// <inheritdoc />
    public Task<bool> IsPaidMutationsKilledAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(false);

    /// <inheritdoc />
    public Task<bool> IsAutoApplyEnabledAsync(Guid tenantId, CancellationToken cancellationToken = default) =>
        Task.FromResult(false);
}
