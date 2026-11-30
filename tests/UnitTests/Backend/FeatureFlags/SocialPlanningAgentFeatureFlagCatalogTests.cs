using FluentAssertions;
using Master.Domain.FeatureFlags;

namespace UnitTests.Backend.FeatureFlags;

/// <summary>
/// Conformidade da feature flag do agente de planejamento editorial no catálogo Master.
/// </summary>
public sealed class SocialPlanningAgentFeatureFlagCatalogTests
{
    /// <summary>
    /// A chave canônica está registrada entre as flags semeadas do MasterDb.
    /// </summary>
    [Fact]
    public void Catalog_IncludesSocialPlanningAgentKey()
    {
        MasterCatalogFeatureFlagKeys.AllSeededKeys.Should().Contain(MasterCatalogFeatureFlagKeys.SocialPlanningAgent);
    }
}