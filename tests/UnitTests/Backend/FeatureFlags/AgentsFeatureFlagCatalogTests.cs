using FluentAssertions;
using Master.Domain.FeatureFlags;

namespace UnitTests.Backend.FeatureFlags;

/// <summary>
/// Conformidade das flags e kill switches da plataforma de agentes no catálogo Master.
/// </summary>
public sealed class AgentsFeatureFlagCatalogTests
{
    /// <summary>
    /// Todas as chaves da subfase 6.2 estão no catálogo semeado.
    /// </summary>
    [Theory]
    [InlineData(MasterCatalogFeatureFlagKeys.AgentsStudio)]
    [InlineData(MasterCatalogFeatureFlagKeys.AgentsSeo)]
    [InlineData(MasterCatalogFeatureFlagKeys.AgentsGeo)]
    [InlineData(MasterCatalogFeatureFlagKeys.AgentsStrategist)]
    [InlineData(MasterCatalogFeatureFlagKeys.AgentsSocialIdeation)]
    [InlineData(MasterCatalogFeatureFlagKeys.AgentsSocialImage)]
    [InlineData(MasterCatalogFeatureFlagKeys.AgentsSocialVideo)]
    [InlineData(MasterCatalogFeatureFlagKeys.AgentsPaidMeta)]
    [InlineData(MasterCatalogFeatureFlagKeys.AgentsPaidGoogle)]
    [InlineData(MasterCatalogFeatureFlagKeys.AgentsPaidTikTok)]
    [InlineData(MasterCatalogFeatureFlagKeys.AgentsPaidBing)]
    [InlineData(MasterCatalogFeatureFlagKeys.AgentsPaidAutoApply)]
    [InlineData(MasterCatalogFeatureFlagKeys.AgentsDispatch)]
    [InlineData(MasterCatalogFeatureFlagKeys.AgentsPaidMutations)]
    public void Catalog_IncludesAgentsKey(string key)
    {
        MasterCatalogFeatureFlagKeys.AllSeededKeys.Should().Contain(key);
    }

    /// <summary>
    /// Os kill switches de agentes nascem desarmados e podem ser ativados.
    /// </summary>
    [Theory]
    [InlineData(MasterCatalogFeatureFlagKeys.AgentsDispatch)]
    [InlineData(MasterCatalogFeatureFlagKeys.AgentsPaidMutations)]
    public void AgentsKillSwitch_StartsDisengaged_AndActivates(string key)
    {
        var killSwitch = FeatureFlag.CreateKillSwitch(
            key: key,
            name: "Kill Switch de agentes",
            description: "Congela dispatch ou escrita paga dos agentes.",
            createdBy: "system@admetricspro.com").Value;

        killSwitch.IsKillSwitch.Should().BeTrue();
        killSwitch.IsEnabled.Should().BeFalse();
        killSwitch.IsKillSwitchActive.Should().BeFalse();

        var activation = killSwitch.ActivateKillSwitch(
            "Incidente operacional na plataforma de agentes",
            "ops@admetricspro.com",
            DateTime.UtcNow);

        activation.IsSuccess.Should().BeTrue();
        killSwitch.IsKillSwitchActive.Should().BeTrue();
    }
}
