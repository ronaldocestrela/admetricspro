using Agents.Application.Runs.DTOs;
using Agents.Domain;
using Agents.Domain.Runs;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using UnitTests.Frontend.Common;
using WebApp.Components.Pages.Agents;
using WebApp.Services.Agents;

namespace UnitTests.Frontend.Agents;

/// <summary>
/// Testes bUnit de <see cref="AgentRunStatusPanel"/>.
/// O cliente HTTP é um substituto. O relógio é falso. Nenhum teste instancia <c>DbContext</c>.
/// </summary>
public sealed class AgentRunStatusPanelTests : BunitTestBase
{
    private readonly IAgentsClient _agentsClient = Substitute.For<IAgentsClient>();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero));

    /// <summary>
    /// Registra o cliente substituto e o relógio falso.
    /// </summary>
    public AgentRunStatusPanelTests()
    {
        Services.AddSingleton(_agentsClient);
        Services.AddSingleton<TimeProvider>(_clock);
    }

    /// <summary>
    /// Corrida <c>Queued</c> consulta na hora, de novo após 2 s, e segue enquanto <c>Running</c>.
    /// </summary>
    [Fact]
    public void Panel_WhenQueuedThenRunning_ShouldPollAgainAfterInterval()
    {
        var workspaceId = Guid.NewGuid();
        var queued = SampleRun(workspaceId, AgentRunStatus.Queued);
        var running = queued with { Status = AgentRunStatus.Running };
        _agentsClient.GetAgentRunAsync(queued.RunId, workspaceId, Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(Result<AgentRunDto>.Success(queued)),
                Task.FromResult(Result<AgentRunDto>.Success(running)));

        var cut = RenderPanel(queued);

        cut.WaitForAssertion(() =>
            _agentsClient.Received(1).GetAgentRunAsync(queued.RunId, workspaceId, Arg.Any<CancellationToken>()));
        cut.WaitForAssertion(() => _clock.HasPendingTimers.Should().BeTrue());

        _clock.Advance(TimeSpan.FromSeconds(2));

        cut.WaitForAssertion(() =>
        {
            _agentsClient.Received(2).GetAgentRunAsync(queued.RunId, workspaceId, Arg.Any<CancellationToken>());
            cut.Find("[data-testid='agent-run-status']").TextContent.Should().Contain("Running");
        });
        cut.WaitForAssertion(() => _clock.HasPendingTimers.Should().BeTrue());
    }

    /// <summary>
    /// Depois de <c>Succeeded</c> o relógio avançado não dispara outro <c>GET</c>.
    /// </summary>
    [Fact]
    public void Panel_WhenSucceeded_ShouldStopPolling()
    {
        var workspaceId = Guid.NewGuid();
        var queued = SampleRun(workspaceId, AgentRunStatus.Queued);
        var succeeded = queued with { Status = AgentRunStatus.Succeeded, ProposalId = Guid.NewGuid() };
        _agentsClient.GetAgentRunAsync(queued.RunId, workspaceId, Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(Result<AgentRunDto>.Success(queued)),
                Task.FromResult(Result<AgentRunDto>.Success(succeeded)));

        var cut = RenderPanel(queued);

        cut.WaitForAssertion(() => _clock.HasPendingTimers.Should().BeTrue());
        _clock.Advance(TimeSpan.FromSeconds(2));

        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='agent-run-status']").TextContent.Should().Contain("Succeeded");
            _agentsClient.Received(2).GetAgentRunAsync(queued.RunId, workspaceId, Arg.Any<CancellationToken>());
        });

        _clock.Advance(TimeSpan.FromSeconds(2));
        cut.WaitForAssertion(() =>
            _agentsClient.Received(2).GetAgentRunAsync(queued.RunId, workspaceId, Arg.Any<CancellationToken>()));
        _clock.HasPendingTimers.Should().BeFalse();
    }

    /// <summary>
    /// Depois de <c>Failed</c> o relógio avançado não dispara outro <c>GET</c>.
    /// </summary>
    [Fact]
    public void Panel_WhenFailed_ShouldStopPollingAndShowFailure()
    {
        var workspaceId = Guid.NewGuid();
        var queued = SampleRun(workspaceId, AgentRunStatus.Queued);
        var failed = queued with
        {
            Status = AgentRunStatus.Failed,
            FailureCode = AgentsErrors.ProposalInvalid.Code,
            FailureDescription = AgentsErrors.ProposalInvalid.Description,
        };
        _agentsClient.GetAgentRunAsync(queued.RunId, workspaceId, Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(Result<AgentRunDto>.Success(queued)),
                Task.FromResult(Result<AgentRunDto>.Success(failed)));

        var cut = RenderPanel(queued);

        cut.WaitForAssertion(() => _clock.HasPendingTimers.Should().BeTrue());
        _clock.Advance(TimeSpan.FromSeconds(2));

        cut.WaitForAssertion(() =>
        {
            var panel = cut.Find("[data-testid='agent-run-status']").TextContent;
            panel.Should().Contain("Failed");
            panel.Should().Contain(AgentsErrors.ProposalInvalid.Code);
            panel.Should().Contain(AgentsErrors.ProposalInvalid.Description);
        });

        _clock.Advance(TimeSpan.FromSeconds(2));
        cut.WaitForAssertion(() =>
            _agentsClient.Received(2).GetAgentRunAsync(queued.RunId, workspaceId, Arg.Any<CancellationToken>()));
        _clock.HasPendingTimers.Should().BeFalse();
    }

    /// <summary>
    /// Snapshot já terminal consulta uma vez e não abre o laço.
    /// </summary>
    [Fact]
    public void Panel_WhenSnapshotAlreadyTerminal_ShouldNotLoop()
    {
        var workspaceId = Guid.NewGuid();
        var succeeded = SampleRun(workspaceId, AgentRunStatus.Succeeded) with { ProposalId = Guid.NewGuid() };
        _agentsClient.GetAgentRunAsync(succeeded.RunId, workspaceId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<AgentRunDto>.Success(succeeded)));

        var cut = RenderPanel(succeeded);

        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='agent-run-status']").TextContent.Should().Contain("Succeeded");
            _agentsClient.Received(1).GetAgentRunAsync(succeeded.RunId, workspaceId, Arg.Any<CancellationToken>());
        });

        _clock.Advance(TimeSpan.FromSeconds(2));
        cut.WaitForAssertion(() =>
            _agentsClient.Received(1).GetAgentRunAsync(succeeded.RunId, workspaceId, Arg.Any<CancellationToken>()));
        _clock.HasPendingTimers.Should().BeFalse();
    }

    /// <summary>
    /// <c>Agents.RunNotFound</c> aparece no painel e encerra o laço.
    /// </summary>
    [Fact]
    public void Panel_WhenRunNotFound_ShouldShowCodeAndStop()
    {
        var workspaceId = Guid.NewGuid();
        var queued = SampleRun(workspaceId, AgentRunStatus.Queued);
        _agentsClient.GetAgentRunAsync(queued.RunId, workspaceId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<AgentRunDto>.Failure(AgentsErrors.RunNotFound)));

        var cut = RenderPanel(queued);

        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid='agent-run-status-error']").TextContent.Should().Contain(AgentsErrors.RunNotFound.Code);
            _agentsClient.Received(1).GetAgentRunAsync(queued.RunId, workspaceId, Arg.Any<CancellationToken>());
        });

        _clock.Advance(TimeSpan.FromSeconds(2));
        cut.WaitForAssertion(() =>
            _agentsClient.Received(1).GetAgentRunAsync(queued.RunId, workspaceId, Arg.Any<CancellationToken>()));
        _clock.HasPendingTimers.Should().BeFalse();
    }

    /// <summary>
    /// <c>Dispose</c> no intervalo cancela o laço: avançar o relógio não consulta de novo.
    /// </summary>
    [Fact]
    public void Panel_WhenDisposedDuringInterval_ShouldNotPollAgain()
    {
        var workspaceId = Guid.NewGuid();
        var queued = SampleRun(workspaceId, AgentRunStatus.Queued);
        _agentsClient.GetAgentRunAsync(queued.RunId, workspaceId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<AgentRunDto>.Success(queued)));

        var cut = RenderPanel(queued);

        cut.WaitForAssertion(() => _clock.HasPendingTimers.Should().BeTrue());
        cut.Instance.Dispose();

        _clock.Advance(TimeSpan.FromSeconds(2));
        _agentsClient.Received(1).GetAgentRunAsync(queued.RunId, workspaceId, Arg.Any<CancellationToken>());
        _clock.HasPendingTimers.Should().BeFalse();
    }

    private IRenderedComponent<AgentRunStatusPanel> RenderPanel(AgentRunDto snapshot) =>
        Render<AgentRunStatusPanel>(parameters => parameters
            .Add(panel => panel.RunId, snapshot.RunId)
            .Add(panel => panel.WorkspaceId, snapshot.WorkspaceId)
            .Add(panel => panel.InitialSnapshot, snapshot));

    private static AgentRunDto SampleRun(Guid workspaceId, AgentRunStatus status) =>
        new(
            Guid.NewGuid(),
            workspaceId,
            AgentKind.Seo,
            status,
            1,
            null,
            null,
            "studio-v1",
            $"{workspaceId:D}:Seo:studio-v1",
            Guid.NewGuid(),
            new DateTime(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc),
            null);
}
