using Agents.Application.Abstractions;
using Agents.Domain.Runs;
using Master.Application.FeatureFlags.Services;
using Master.Domain.FeatureFlags;

namespace WebApi.AgentsFlags;

/// <summary>
/// Avalia as flags e kill switches da plataforma de agentes via catálogo Master.
/// </summary>
public sealed class AgentsFeatureFlagPolicy : IAgentsFeaturePolicy
{
    private readonly IFeatureFlagService _featureFlagService;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AgentsFeatureFlagPolicy"/>.
    /// </summary>
    /// <param name="featureFlagService">Serviço de feature flags.</param>
    public AgentsFeatureFlagPolicy(IFeatureFlagService featureFlagService)
    {
        _featureFlagService = featureFlagService ?? throw new ArgumentNullException(nameof(featureFlagService));
    }

    /// <inheritdoc />
    public async Task<bool> IsRunEnabledAsync(Guid tenantId, AgentKind kind, CancellationToken cancellationToken = default)
    {
        var studio = await _featureFlagService.IsFeatureEnabledAsync(
            MasterCatalogFeatureFlagKeys.AgentsStudio,
            tenantId,
            cancellationToken);
        if (!studio)
        {
            return false;
        }

        var kindKey = KindKey(kind);
        if (kindKey is null)
        {
            return false;
        }

        return await _featureFlagService.IsFeatureEnabledAsync(kindKey, tenantId, cancellationToken);
    }

    /// <inheritdoc />
    public Task<bool> IsDispatchKilledAsync(CancellationToken cancellationToken = default) =>
        _featureFlagService.IsFeatureEnabledAsync(
            MasterCatalogFeatureFlagKeys.AgentsDispatch,
            cancellationToken: cancellationToken);

    /// <inheritdoc />
    public Task<bool> IsPaidMutationsKilledAsync(CancellationToken cancellationToken = default) =>
        _featureFlagService.IsFeatureEnabledAsync(
            MasterCatalogFeatureFlagKeys.AgentsPaidMutations,
            cancellationToken: cancellationToken);

    /// <inheritdoc />
    public Task<bool> IsAutoApplyEnabledAsync(Guid tenantId, CancellationToken cancellationToken = default) =>
        _featureFlagService.IsFeatureEnabledAsync(
            MasterCatalogFeatureFlagKeys.AgentsPaidAutoApply,
            tenantId,
            cancellationToken);

    private static string? KindKey(AgentKind kind) => kind switch
    {
        AgentKind.Seo => MasterCatalogFeatureFlagKeys.AgentsSeo,
        AgentKind.Geo => MasterCatalogFeatureFlagKeys.AgentsGeo,
        AgentKind.Strategist => MasterCatalogFeatureFlagKeys.AgentsStrategist,
        AgentKind.SocialIdeation => MasterCatalogFeatureFlagKeys.AgentsSocialIdeation,
        AgentKind.ImageGeneration => MasterCatalogFeatureFlagKeys.AgentsSocialImage,
        AgentKind.VideoGeneration => MasterCatalogFeatureFlagKeys.AgentsSocialVideo,
        AgentKind.PaidMeta => MasterCatalogFeatureFlagKeys.AgentsPaidMeta,
        AgentKind.PaidGoogle => MasterCatalogFeatureFlagKeys.AgentsPaidGoogle,
        AgentKind.PaidTikTok => MasterCatalogFeatureFlagKeys.AgentsPaidTikTok,
        AgentKind.PaidBing => MasterCatalogFeatureFlagKeys.AgentsPaidBing,
        _ => null,
    };
}
