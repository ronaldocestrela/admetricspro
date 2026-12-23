using Agents.Application.Runs;
using Agents.Domain.Runs;
using FluentAssertions;
using Xunit;

namespace UnitTests.Backend.Agents.Application;

/// <summary>
/// A política padrão do módulo nasce com flags desligadas e kill switches desarmados.
/// </summary>
public sealed class DisabledAgentsFeaturePolicyTests
{
    private readonly DisabledAgentsFeaturePolicy _policy = new();
    private readonly Guid _tenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    /// <summary>
    /// Estúdio e kind nascem desligados.
    /// </summary>
    [Theory]
    [InlineData(AgentKind.Seo)]
    [InlineData(AgentKind.PaidMeta)]
    public async Task IsRunEnabledAsync_DeveNascerDesligado(AgentKind kind)
    {
        var enabled = await _policy.IsRunEnabledAsync(_tenantId, kind, CancellationToken.None);

        enabled.Should().BeFalse();
    }

    /// <summary>
    /// Kill switches da política padrão permanecem desarmados.
    /// </summary>
    [Fact]
    public async Task KillSwitches_DevemNascerDesarmados()
    {
        (await _policy.IsDispatchKilledAsync(CancellationToken.None)).Should().BeFalse();
        (await _policy.IsPaidMutationsKilledAsync(CancellationToken.None)).Should().BeFalse();
        (await _policy.IsAutoApplyEnabledAsync(_tenantId, CancellationToken.None)).Should().BeFalse();
    }
}
