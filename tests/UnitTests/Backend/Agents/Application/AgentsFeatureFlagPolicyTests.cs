using Agents.Domain.Runs;
using FluentAssertions;
using Master.Application.FeatureFlags.Services;
using Master.Domain.FeatureFlags;
using NSubstitute;
using WebApi.AgentsFlags;
using Xunit;

namespace UnitTests.Backend.Agents.Application;

/// <summary>
/// Resolução no host das flags do estúdio e do kind.
/// </summary>
public sealed class AgentsFeatureFlagPolicyTests
{
    private readonly Guid _tenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    /// <summary>
    /// Corrida só liga quando estúdio e kind estão habilitados.
    /// </summary>
    [Fact]
    public async Task IsRunEnabledAsync_ExigeStudioEKind()
    {
        var flags = Substitute.For<IFeatureFlagService>();
        flags.IsFeatureEnabledAsync(MasterCatalogFeatureFlagKeys.AgentsStudio, _tenantId, Arg.Any<CancellationToken>())
            .Returns(true);
        flags.IsFeatureEnabledAsync(MasterCatalogFeatureFlagKeys.AgentsSeo, _tenantId, Arg.Any<CancellationToken>())
            .Returns(true);
        flags.IsFeatureEnabledAsync(MasterCatalogFeatureFlagKeys.AgentsGeo, _tenantId, Arg.Any<CancellationToken>())
            .Returns(false);

        var policy = new AgentsFeatureFlagPolicy(flags);

        (await policy.IsRunEnabledAsync(_tenantId, AgentKind.Seo)).Should().BeTrue();
        (await policy.IsRunEnabledAsync(_tenantId, AgentKind.Geo)).Should().BeFalse();
    }

    /// <summary>
    /// Estúdio desligado recusa qualquer kind mesmo com a flag do kind ligada.
    /// </summary>
    [Fact]
    public async Task IsRunEnabledAsync_QuandoStudioDesligado_DeveRecusar()
    {
        var flags = Substitute.For<IFeatureFlagService>();
        flags.IsFeatureEnabledAsync(MasterCatalogFeatureFlagKeys.AgentsStudio, _tenantId, Arg.Any<CancellationToken>())
            .Returns(false);
        flags.IsFeatureEnabledAsync(MasterCatalogFeatureFlagKeys.AgentsSeo, _tenantId, Arg.Any<CancellationToken>())
            .Returns(true);

        var policy = new AgentsFeatureFlagPolicy(flags);

        (await policy.IsRunEnabledAsync(_tenantId, AgentKind.Seo)).Should().BeFalse();
    }
}
