using Agents.Application.Runs;
using Agents.Domain.Runs;
using FluentAssertions;
using Xunit;

namespace UnitTests.Backend.Agents.Application;

/// <summary>
/// Testes do agente falso que devolve o JSON mínimo aceito pelo gate (Subfase 4.1).
/// </summary>
public sealed class FakeAgentRunExecutorTests
{
    /// <summary>
    /// O agente falso devolve o objeto JSON mínimo, sem chamar modelo.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_DeveRetornarJsonMinimoAceito()
    {
        var run = AgentRun.Queue(Guid.NewGuid(), AgentKind.Seo, "fake-key", Guid.NewGuid()).Value;
        run.MarkRunning().IsSuccess.Should().BeTrue();
        var executor = new FakeAgentRunExecutor();

        var result = await executor.ExecuteAsync(run, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(FakeAgentRunExecutor.MinimumPayloadJson);
    }
}
