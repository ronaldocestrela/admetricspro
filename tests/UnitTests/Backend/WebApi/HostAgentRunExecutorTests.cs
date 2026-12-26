using Agents.Application.Runs;
using Agents.Domain.Runs;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using FluentAssertions;
using NSubstitute;
using SiteIntelligence.Application.Reports.Commands.DiscardSiteReport;
using SiteIntelligence.Application.Reports.Commands.RecordSiteReport;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;
using WebApi.AgentsRuns;

namespace UnitTests.Backend.HostAgents;

/// <summary>
/// Testes do executor do host que despacha Seo/Geo para SiteIntelligence (Subfase 1.3).
/// </summary>
public sealed class HostAgentRunExecutorTests
{
    private readonly ICommandBus _bus = Substitute.For<ICommandBus>();
    private readonly FakeAgentRunExecutor _fallback = new();

    /// <summary>
    /// Corrida Seo grava o relatório e devolve JSON com reportId, sem chamar crawl nem modelo.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_QuandoSeo_DeveGravarRelatorioEDevolverReportId()
    {
        var run = Running(AgentKind.Seo);
        var reportId = Guid.Parse("9b2c1d70-4e5f-4a61-8c3d-2e1f0a9b8c7d");
        _bus.SendAsync(Arg.Any<RecordSiteReportCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result<Guid>.Success(reportId));
        var executor = CreateExecutor();

        var outcome = await executor.ExecuteAsync(run, CancellationToken.None);

        outcome.Payload.IsSuccess.Should().BeTrue();
        outcome.Payload.Value.Should().Contain(reportId.ToString("D"));
        outcome.Payload.Value.Should().Contain("\"schema\":\"siteintel.report.v1\"");
        outcome.Payload.Value.Should().Contain("\"kind\":\"Seo\"");
        outcome.ProviderCalled.Should().BeFalse();
        outcome.Usage.LanguageTokens.Should().Be(0);
        outcome.Usage.SiteCrawls.Should().Be(0);
        await _bus.Received(1).SendAsync(
            Arg.Is<RecordSiteReportCommand>(command =>
                command.WorkspaceId == run.WorkspaceId
                && command.Kind == SiteReportKind.Seo
                && command.RunId == run.Id),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Corrida Geo usa o mesmo stub e o kind Geo no JSON.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_QuandoGeo_DeveGravarRelatorioGeo()
    {
        var run = Running(AgentKind.Geo);
        var reportId = Guid.NewGuid();
        _bus.SendAsync(Arg.Any<RecordSiteReportCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result<Guid>.Success(reportId));
        var executor = CreateExecutor();

        var outcome = await executor.ExecuteAsync(run, CancellationToken.None);

        outcome.Payload.IsSuccess.Should().BeTrue();
        outcome.Payload.Value.Should().Contain("\"kind\":\"Geo\"");
        await _bus.Received(1).SendAsync(
            Arg.Is<RecordSiteReportCommand>(command => command.Kind == SiteReportKind.Geo),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Strategist continua no agente falso e não chama SiteIntelligence.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_QuandoStrategist_DeveDelegarAoFake()
    {
        var run = Running(AgentKind.Strategist);
        var executor = CreateExecutor();

        var outcome = await executor.ExecuteAsync(run, CancellationToken.None);

        outcome.Payload.IsSuccess.Should().BeTrue();
        outcome.Payload.Value.Should().Be(FakeAgentRunExecutor.MinimumPayloadJson);
        await _bus.DidNotReceive().SendAsync(Arg.Any<RecordSiteReportCommand>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Falha do comando de relatório vira falha do executor com o código Site.*.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_QuandoRelatorioFalha_DevePropagarCodigoSite()
    {
        var run = Running(AgentKind.Seo);
        _bus.SendAsync(Arg.Any<RecordSiteReportCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result<Guid>.Failure(SiteIntelligenceErrors.WorkspaceRequired));
        var executor = CreateExecutor();

        var outcome = await executor.ExecuteAsync(run, CancellationToken.None);

        outcome.Payload.IsFailure.Should().BeTrue();
        outcome.Payload.Error.Code.Should().Be(SiteIntelligenceErrors.WorkspaceRequired.Code);
        outcome.ProviderCalled.Should().BeFalse();
    }

    /// <summary>
    /// Compensate de Seo descarta o relatório da corrida.
    /// </summary>
    [Fact]
    public async Task CompensateAsync_QuandoSeo_DeveDescartarRelatorio()
    {
        var run = Running(AgentKind.Seo);
        _bus.SendAsync(Arg.Any<DiscardSiteReportCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        var executor = CreateExecutor();

        await executor.CompensateAsync(run, CancellationToken.None);

        await _bus.Received(1).SendAsync(
            Arg.Is<DiscardSiteReportCommand>(command => command.RunId == run.Id),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Compensate de Strategist não chama SiteIntelligence.
    /// </summary>
    [Fact]
    public async Task CompensateAsync_QuandoStrategist_NaoDeveDescartar()
    {
        var run = Running(AgentKind.Strategist);
        var executor = CreateExecutor();

        await executor.CompensateAsync(run, CancellationToken.None);

        await _bus.DidNotReceive().SendAsync(Arg.Any<DiscardSiteReportCommand>(), Arg.Any<CancellationToken>());
    }

    private HostAgentRunExecutor CreateExecutor() => new(_bus, _fallback);

    private static AgentRun Running(AgentKind kind)
    {
        var run = AgentRun.Queue(Guid.NewGuid(), kind, "host-key", Guid.NewGuid()).Value;
        run.MarkRunning().IsSuccess.Should().BeTrue();
        return run;
    }
}
