using System.Text.Json;
using Agents.Application.Abstractions;
using Agents.Application.Runs;
using Agents.Domain.Runs;
using Agents.Domain.Usage;
using BuildingBlocks.Application.Messaging;
using SiteIntelligence.Application.Reports.Commands.DiscardSiteReport;
using SiteIntelligence.Application.Reports.Commands.RecordSiteReport;
using SiteIntelligence.Domain.Reports;

namespace WebApi.AgentsRuns;

/// <summary>
/// Executor do host: corridas Seo e Geo gravam relatório em SiteIntelligence; os demais kinds usam o agente falso.
/// </summary>
public sealed class HostAgentRunExecutor : IAgentRunExecutor
{
    /// <summary>
    /// Schema do JSON de proposta que referencia o relatório.
    /// </summary>
    public const string ReportSchema = "siteintel.report.v1";

    private readonly ICommandBus _bus;
    private readonly FakeAgentRunExecutor _fallback;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="HostAgentRunExecutor"/>.
    /// </summary>
    /// <param name="bus">Barramento in-process para os comandos de SiteIntelligence.</param>
    /// <param name="fallback">Agente falso dos kinds ainda sem relatório.</param>
    public HostAgentRunExecutor(ICommandBus bus, FakeAgentRunExecutor fallback)
    {
        _bus = bus ?? throw new ArgumentNullException(nameof(bus));
        _fallback = fallback ?? throw new ArgumentNullException(nameof(fallback));
    }

    /// <inheritdoc />
    public async Task<AgentRunExecutionOutcome> ExecuteAsync(AgentRun run, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(run);
        cancellationToken.ThrowIfCancellationRequested();

        if (!TryMapKind(run.Kind, out var reportKind))
        {
            return await _fallback.ExecuteAsync(run, cancellationToken);
        }

        var recorded = await _bus.SendAsync(
            new RecordSiteReportCommand(run.WorkspaceId, reportKind, run.Id),
            cancellationToken);
        if (recorded.IsFailure)
        {
            return AgentRunExecutionOutcome.Failure(recorded.Error, providerCalled: false, AgentUsageReport.Zero);
        }

        var payload = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["schema"] = ReportSchema,
            ["reportId"] = recorded.Value.ToString("D"),
            ["kind"] = reportKind.ToString(),
        });

        return AgentRunExecutionOutcome.Success(payload, providerCalled: false, AgentUsageReport.Zero);
    }

    /// <inheritdoc />
    public async Task CompensateAsync(AgentRun run, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(run);
        cancellationToken.ThrowIfCancellationRequested();

        if (!TryMapKind(run.Kind, out _))
        {
            await _fallback.CompensateAsync(run, cancellationToken);
            return;
        }

        await _bus.SendAsync(new DiscardSiteReportCommand(run.Id), cancellationToken);
    }

    private static bool TryMapKind(AgentKind kind, out SiteReportKind reportKind)
    {
        switch (kind)
        {
            case AgentKind.Seo:
                reportKind = SiteReportKind.Seo;
                return true;
            case AgentKind.Geo:
                reportKind = SiteReportKind.Geo;
                return true;
            default:
                reportKind = default;
                return false;
        }
    }
}
