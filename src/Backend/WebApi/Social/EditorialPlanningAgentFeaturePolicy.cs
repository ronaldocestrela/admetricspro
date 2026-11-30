using Master.Application.FeatureFlags.Services;
using Master.Domain.FeatureFlags;
using SocialPublishing.Application.Abstractions;

namespace WebApi.Social;

/// <summary>
/// Avalia a feature flag <c>social.planning.agent</c> via catálogo Master.
/// </summary>
public sealed class EditorialPlanningAgentFeaturePolicy : IEditorialPlanningAgentPolicy
{
    private readonly IFeatureFlagService _featureFlagService;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="EditorialPlanningAgentFeaturePolicy"/>.
    /// </summary>
    /// <param name="featureFlagService">Serviço de feature flags.</param>
    public EditorialPlanningAgentFeaturePolicy(IFeatureFlagService featureFlagService)
    {
        _featureFlagService = featureFlagService ?? throw new ArgumentNullException(nameof(featureFlagService));
    }

    /// <inheritdoc />
    public Task<bool> IsAgentEnabledAsync(Guid tenantId, CancellationToken cancellationToken = default) =>
        _featureFlagService.IsFeatureEnabledAsync(MasterCatalogFeatureFlagKeys.SocialPlanningAgent, tenantId, cancellationToken);
}