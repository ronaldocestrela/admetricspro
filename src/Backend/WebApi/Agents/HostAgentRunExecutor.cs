using System.Text.Json;
using Agents.Application.Abstractions;
using Agents.Application.Runs;
using Agents.Domain;
using Agents.Domain.Runs;
using Agents.Domain.Usage;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using SiteIntelligence.Application.Reports.Commands.BuildGeoReport;
using SiteIntelligence.Application.Reports.Commands.BuildSeoReport;
using SiteIntelligence.Application.Reports.Commands.DiscardSiteReport;
using SiteIntelligence.Application.Reports.Commands.GenerateSiteReportPdf;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;
using Tenants.Application.Workspaces.Queries.GetWorkspaceById;

namespace WebApi.AgentsRuns;

/// <summary>
/// Executor do host: Seo e Geo montam o relatório com síntese opcional e tentam o PDF; os demais kinds usam o agente falso.
/// </summary>
public sealed class HostAgentRunExecutor : IAgentRunExecutor
{
    /// <summary>
    /// Schema do JSON de proposta que referencia o relatório.
    /// </summary>
    public const string ReportSchema = "siteintel.report.v1";

    private readonly ICommandBus _bus;
    private readonly FakeAgentRunExecutor _fallback;
    private readonly IClientDossierRepository _dossiers;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="HostAgentRunExecutor"/>.
    /// </summary>
    /// <param name="bus">Barramento in-process para comandos de SiteIntelligence e consulta de workspace.</param>
    /// <param name="fallback">Agente falso dos kinds ainda sem relatório.</param>
    /// <param name="dossiers">Repositório do dossiê vigente. A leitura não passa pela consulta HTTP com RBAC, porque o consumidor restaura só o tenant.</param>
    public HostAgentRunExecutor(
        ICommandBus bus,
        FakeAgentRunExecutor fallback,
        IClientDossierRepository dossiers)
    {
        _bus = bus ?? throw new ArgumentNullException(nameof(bus));
        _fallback = fallback ?? throw new ArgumentNullException(nameof(fallback));
        _dossiers = dossiers ?? throw new ArgumentNullException(nameof(dossiers));
    }

    /// <inheritdoc />
    public async Task<AgentRunExecutionOutcome> ExecuteAsync(AgentRun run, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(run);
        cancellationToken.ThrowIfCancellationRequested();

        if (run.Kind == AgentKind.Seo)
        {
            return await ExecuteSeoAsync(run, cancellationToken);
        }

        if (run.Kind == AgentKind.Geo)
        {
            return await ExecuteGeoAsync(run, cancellationToken);
        }

        return await _fallback.ExecuteAsync(run, cancellationToken);
    }

    /// <inheritdoc />
    public async Task CompensateAsync(AgentRun run, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(run);
        cancellationToken.ThrowIfCancellationRequested();

        if (run.Kind is not (AgentKind.Seo or AgentKind.Geo))
        {
            await _fallback.CompensateAsync(run, cancellationToken);
            return;
        }

        await _bus.SendAsync(new DiscardSiteReportCommand(run.Id), cancellationToken);
    }

    private async Task<AgentRunExecutionOutcome> ExecuteSeoAsync(AgentRun run, CancellationToken cancellationToken)
    {
        var dossier = await _dossiers.GetCurrentByWorkspaceAsync(run.WorkspaceId, cancellationToken);
        if (dossier is null)
        {
            return AgentRunExecutionOutcome.Failure(AgentsErrors.DossierNotFound, providerCalled: false, AgentUsageReport.Zero);
        }

        var workspace = await _bus.QueryAsync(new GetWorkspaceByIdQuery(run.WorkspaceId), cancellationToken);
        var workspaceName = workspace.IsSuccess ? workspace.Value.Name : null;

        var built = await _bus.SendAsync(
            new BuildSeoReportCommand(
                run.WorkspaceId,
                run.Id,
                dossier.SiteUrl,
                workspaceName,
                dossier.Offer,
                dossier.Market.Country,
                dossier.Market.City),
            cancellationToken);
        if (built.IsFailure)
        {
            var crawled = CrawlWasAttempted(built.Error);
            return AgentRunExecutionOutcome.Failure(
                built.Error,
                crawled,
                crawled ? new AgentUsageReport(0, 0, 0, 1) : AgentUsageReport.Zero);
        }

        await _bus.SendAsync(
            new GenerateSiteReportPdfCommand(built.Value.Id, run.WorkspaceId),
            cancellationToken);

        return AgentRunExecutionOutcome.Success(
            SerializeReport(built.Value.Id, SiteReportKind.Seo),
            providerCalled: true,
            new AgentUsageReport(built.Value.SynthesisLanguageTokens, 0, 0, 1));
    }

    private async Task<AgentRunExecutionOutcome> ExecuteGeoAsync(AgentRun run, CancellationToken cancellationToken)
    {
        var dossier = await _dossiers.GetCurrentByWorkspaceAsync(run.WorkspaceId, cancellationToken);
        if (dossier is null)
        {
            return AgentRunExecutionOutcome.Failure(AgentsErrors.DossierNotFound, providerCalled: false, AgentUsageReport.Zero);
        }

        var workspace = await _bus.QueryAsync(new GetWorkspaceByIdQuery(run.WorkspaceId), cancellationToken);
        var workspaceName = workspace.IsSuccess ? workspace.Value.Name : null;

        var built = await _bus.SendAsync(
            new BuildGeoReportCommand(
                run.WorkspaceId,
                run.Id,
                dossier.SiteUrl,
                workspaceName,
                dossier.Offer,
                dossier.Market.Country,
                dossier.Market.City),
            cancellationToken);
        if (built.IsFailure)
        {
            var crawled = CrawlWasAttempted(built.Error);
            return AgentRunExecutionOutcome.Failure(
                built.Error,
                crawled,
                crawled ? new AgentUsageReport(0, 0, 0, 1) : AgentUsageReport.Zero);
        }

        await _bus.SendAsync(
            new GenerateSiteReportPdfCommand(built.Value.Report.Id, run.WorkspaceId),
            cancellationToken);

        return AgentRunExecutionOutcome.Success(
            SerializeReport(built.Value.Report.Id, SiteReportKind.Geo),
            providerCalled: true,
            new AgentUsageReport(
                built.Value.Report.SynthesisLanguageTokens,
                0,
                0,
                built.Value.CrawlPerformed ? 1 : 0));
    }

    private static bool CrawlWasAttempted(Error error) =>
        error.Code is "Site.UrlUnreachable" or "Site.ReportInvalid";

    private static string SerializeReport(Guid reportId, SiteReportKind kind) =>
        JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["schema"] = ReportSchema,
            ["reportId"] = reportId.ToString("D"),
            ["kind"] = kind.ToString(),
        });
}
