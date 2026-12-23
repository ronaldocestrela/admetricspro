using Agents.Application.Runs;
using Agents.Domain;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using Xunit;

namespace UnitTests.Backend.Agents.Application;

/// <summary>
/// Guarda de escrita paga: kill switch armado recusa sem I/O de rede.
/// </summary>
public sealed class AgentsPaidMutationGuardTests
{
    /// <summary>
    /// Kill switch armado devolve Agents.PaidMutationsKilled.
    /// </summary>
    [Fact]
    public async Task EnsureAllowedAsync_QuandoKillArmado_DeveRetornarPaidMutationsKilled()
    {
        var policy = new StubAgentsFeaturePolicy { PaidMutationsKilled = true };
        var guard = new AgentsPaidMutationGuard(policy);

        var result = await guard.EnsureAllowedAsync(CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(AgentsErrors.PaidMutationsKilled.Code);
        result.Error.Type.Should().Be(ErrorType.Conflict);
    }

    /// <summary>
    /// Kill switch desarmado autoriza a escrita.
    /// </summary>
    [Fact]
    public async Task EnsureAllowedAsync_QuandoKillDesarmado_DeveAutorizar()
    {
        var guard = new AgentsPaidMutationGuard(new StubAgentsFeaturePolicy());

        var result = await guard.EnsureAllowedAsync(CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }
}
