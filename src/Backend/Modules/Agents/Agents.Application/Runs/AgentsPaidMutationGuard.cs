using Agents.Application.Abstractions;
using Agents.Domain;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Runs;

/// <summary>
/// Avalia o kill switch de mutações pagas antes de qualquer comando de escrita em Integrations.
/// </summary>
public sealed class AgentsPaidMutationGuard : IAgentsPaidMutationGuard
{
    private readonly IAgentsFeaturePolicy _features;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AgentsPaidMutationGuard"/>.
    /// </summary>
    /// <param name="features">Política de flags e kill switches.</param>
    public AgentsPaidMutationGuard(IAgentsFeaturePolicy features)
    {
        _features = features ?? throw new ArgumentNullException(nameof(features));
    }

    /// <inheritdoc />
    public async Task<Result> EnsureAllowedAsync(CancellationToken cancellationToken = default)
    {
        if (await _features.IsPaidMutationsKilledAsync(cancellationToken))
        {
            return Result.Failure(AgentsErrors.PaidMutationsKilled);
        }

        return Result.Success();
    }
}
