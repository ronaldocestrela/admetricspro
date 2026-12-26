using Agents.Application.Runs;
using Agents.Domain.Runs;
using Agents.Domain.Usage;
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

        result.Payload.IsSuccess.Should().BeTrue();
        result.Payload.Value.Should().Be(FakeAgentRunExecutor.MinimumPayloadJson);
        result.ProviderCalled.Should().BeTrue();
        result.Usage.LanguageTokens.Should().Be(8_000);
        result.Usage.SiteCrawls.Should().Be(1);
        result.Usage.Images.Should().Be(0);
        result.Usage.VideoSeconds.Should().Be(0);
    }

    /// <summary>
    /// Compensate do agente falso é no-op e não lança.
    /// </summary>
    [Fact]
    public async Task CompensateAsync_DeveSerNoOp()
    {
        var run = AgentRun.Queue(Guid.NewGuid(), AgentKind.Seo, "fake-key", Guid.NewGuid()).Value;
        run.MarkRunning().IsSuccess.Should().BeTrue();
        var executor = new FakeAgentRunExecutor();

        var act = async () => await executor.CompensateAsync(run, CancellationToken.None);

        await act.Should().NotThrowAsync();
    }
}
