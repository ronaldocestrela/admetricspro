using System.Text.Json;
using Agents.Application.Abstractions;
using Agents.Application.Runs;
using Agents.Application.Strategy;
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
/// Executor do host: Seo e Geo montam o relatório; Strategist monta o pacote e chama o modelo; os demais kinds usam o agente falso.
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
    private readonly IStrategyInputAssembler? _strategyAssembler;
    private readonly IDigitalStrategistAgent? _strategist;
    private readonly StrategyProposalGate _strategyGate = new();

    /// <summary>
    /// Inicializa uma nova instância de <see cref="HostAgentRunExecutor"/>.
    /// </summary>
    /// <param name="bus">Barramento in-process para comandos de SiteIntelligence e consulta de workspace.</param>
    /// <param name="fallback">Agente falso dos kinds ainda sem relatório.</param>
    /// <param name="dossiers">Repositório do dossiê vigente. A leitura não passa pela consulta HTTP com RBAC, porque o consumidor restaura só o tenant.</param>
    /// <param name="strategyAssembler">Monta o pacote do estrategista. Nulo só nos testes de Seo/Geo.</param>
    /// <param name="strategist">Porta do modelo do estrategista. Nulo só nos testes de Seo/Geo.</param>
    public HostAgentRunExecutor(
        ICommandBus bus,
        FakeAgentRunExecutor fallback,
        IClientDossierRepository dossiers,
        IStrategyInputAssembler? strategyAssembler = null,
        IDigitalStrategistAgent? strategist = null)
    {
        _bus = bus ?? throw new ArgumentNullException(nameof(bus));
        _fallback = fallback ?? throw new ArgumentNullException(nameof(fallback));
        _dossiers = dossiers ?? throw new ArgumentNullException(nameof(dossiers));
        _strategyAssembler = strategyAssembler;
        _strategist = strategist;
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

        if (run.Kind == AgentKind.Strategist)
        {
            return await ExecuteStrategistAsync(run, cancellationToken);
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

    private async Task<AgentRunExecutionOutcome> ExecuteStrategistAsync(AgentRun run, CancellationToken cancellationToken)
    {
        if (_strategyAssembler is null || _strategist is null)
        {
            return AgentRunExecutionOutcome.Failure(StrategyErrors.ProviderUnavailable, providerCalled: false, AgentUsageReport.Zero);
        }

        var assembled = await _strategyAssembler.AssembleAsync(run.WorkspaceId, cancellationToken);
        if (assembled.IsFailure)
        {
            return AgentRunExecutionOutcome.Failure(assembled.Error, providerCalled: false, AgentUsageReport.Zero);
        }

        var first = await _strategist.GenerateAsync(assembled.Value, correctionHint: null, cancellationToken);
        if (first.IsFailure)
        {
            var providerCalled = first.Error.Code != StrategyErrors.ProviderUnavailable.Code;
            return AgentRunExecutionOutcome.Failure(
                first.Error,
                providerCalled,
                providerCalled ? new AgentUsageReport(0, 0, 0, 0) : AgentUsageReport.Zero);
        }

        var tokens = first.Value.LanguageTokens;
        var stamped = StrategyDocumentStamper.Stamp(first.Value.PayloadJson, assembled.Value);
        var gate = await _strategyGate.EvaluateAsync(stamped, cancellationToken);
        if (gate.IsSuccess)
        {
            return AgentRunExecutionOutcome.Success(gate.Value.PayloadJson, providerCalled: true, new AgentUsageReport(tokens, 0, 0, 0));
        }

        var correction = await _strategist.GenerateAsync(
            assembled.Value,
            $"{gate.Error.Code}: {gate.Error.Description}",
            cancellationToken);
        if (correction.IsFailure)
        {
            if (correction.Error is ITransientIntegrationFailure)
            {
                return AgentRunExecutionOutcome.Failure(correction.Error, providerCalled: true, new AgentUsageReport(tokens, 0, 0, 0));
            }

            return AgentRunExecutionOutcome.Failure(
                AgentsErrors.ProposalInvalid,
                providerCalled: true,
                new AgentUsageReport(tokens, 0, 0, 0));
        }

        tokens += correction.Value.LanguageTokens;
        var stampedCorrection = StrategyDocumentStamper.Stamp(correction.Value.PayloadJson, assembled.Value);
        var second = await _strategyGate.EvaluateAsync(stampedCorrection, cancellationToken);
        if (second.IsFailure)
        {
            return AgentRunExecutionOutcome.Failure(
                AgentsErrors.ProposalInvalid,
                providerCalled: true,
                new AgentUsageReport(tokens, 0, 0, 0));
        }

        return AgentRunExecutionOutcome.Success(
            second.Value.PayloadJson,
            providerCalled: true,
            new AgentUsageReport(tokens, 0, 0, 0));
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
