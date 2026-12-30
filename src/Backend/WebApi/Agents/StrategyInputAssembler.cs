using System.Text.Json;
using Agents.Application.Abstractions;
using Agents.Application.Strategy;
using Agents.Domain;
using Agents.Domain.Dossiers;
using Agents.Domain.Runs;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using Integrations.Application.Campaigns.DTOs;
using Integrations.Application.Campaigns.Queries.GetCampaignMetrics;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Domain.Reports;
using SocialPublishing.Application.Abstractions;
using Tenants.Application.Integrations.Repositories;

namespace WebApi.AgentsRuns;

/// <summary>
/// Monta o pacote de entrada do estrategista no host. Copia DTOs e não entrega repositório alheio ao builder.
/// </summary>
public sealed class StrategyInputAssembler : IStrategyInputAssembler
{
    private readonly IClientDossierRepository _dossiers;
    private readonly IBrandVoiceRepository _brandVoices;
    private readonly ISiteReportRepository _reports;
    private readonly IAgentProposalRepository _proposals;
    private readonly IConnectedAdAccountRepository _adAccounts;
    private readonly IOrganicConnectionRepository _organic;
    private readonly ICommandBus _bus;
    private readonly TimeProvider _clock;

    /// <summary>
    /// Inicializa o assembler com as leituras do host.
    /// </summary>
    /// <param name="dossiers">Dossiê vigente. O consumidor não tem JWT para a consulta HTTP.</param>
    /// <param name="brandVoices">Brand Voice do workspace.</param>
    /// <param name="reports">Relatórios SEO e GEO.</param>
    /// <param name="proposals">Propostas aprovadas vigentes.</param>
    /// <param name="adAccounts">Contas pagas conectadas.</param>
    /// <param name="organic">Conexões orgânicas.</param>
    /// <param name="bus">Consulta de métricas pagas, sem RBAC de usuário.</param>
    /// <param name="clock">Relógio UTC da janela de 28 dias.</param>
    public StrategyInputAssembler(
        IClientDossierRepository dossiers,
        IBrandVoiceRepository brandVoices,
        ISiteReportRepository reports,
        IAgentProposalRepository proposals,
        IConnectedAdAccountRepository adAccounts,
        IOrganicConnectionRepository organic,
        ICommandBus bus,
        TimeProvider clock)
    {
        _dossiers = dossiers ?? throw new ArgumentNullException(nameof(dossiers));
        _brandVoices = brandVoices ?? throw new ArgumentNullException(nameof(brandVoices));
        _reports = reports ?? throw new ArgumentNullException(nameof(reports));
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
        _adAccounts = adAccounts ?? throw new ArgumentNullException(nameof(adAccounts));
        _organic = organic ?? throw new ArgumentNullException(nameof(organic));
        _bus = bus ?? throw new ArgumentNullException(nameof(bus));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    /// <summary>
    /// Lê as fontes do workspace e devolve o pacote. Sem dossiê: <see cref="AgentsErrors.DossierNotFound"/>.
    /// </summary>
    /// <param name="workspaceId">Workspace da corrida.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O pacote ou falha de negócio.</returns>
    public async Task<Result<StrategyInputPackage>> AssembleAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var dossier = await _dossiers.GetCurrentByWorkspaceAsync(workspaceId, cancellationToken);
        if (dossier is null)
        {
            return Result<StrategyInputPackage>.Failure(AgentsErrors.DossierNotFound);
        }

        var windowEnd = _clock.GetUtcNow().UtcDateTime;
        var windowStart = windowEnd.AddDays(-28);

        var brandVoice = await _brandVoices.GetByWorkspaceAsync(workspaceId, cancellationToken);
        var seo = await ResolveReportAsync(workspaceId, SiteReportKind.Seo, AgentKind.Seo, cancellationToken);
        var geo = await ResolveReportAsync(workspaceId, SiteReportKind.Geo, AgentKind.Geo, cancellationToken);

        var accounts = await _adAccounts.GetByWorkspaceIdAsync(workspaceId, cancellationToken);
        var organic = await _organic.ListByWorkspaceAsync(workspaceId, cancellationToken);
        var hasPaid = accounts.Count > 0;
        var hasOrganic = organic.Count > 0;

        StrategyPaidMetricsSlice? paidMetrics = null;
        if (hasPaid)
        {
            paidMetrics = await LoadPaidMetricsAsync(workspaceId, windowStart, windowEnd, cancellationToken);
        }

        StrategySocialMetricsSlice? socialMetrics = null;
        if (hasOrganic)
        {
            socialMetrics = new StrategySocialMetricsSlice(
                organic.Select(connection => connection.Platform.ToString()).Distinct().ToList(),
                Followers: null,
                Engagement: null);
        }

        var sources = new StrategyInputSources(
            workspaceId,
            ToDossierSlice(dossier),
            brandVoice is null
                ? null
                : new StrategyBrandVoiceSlice(
                    brandVoice.Id,
                    brandVoice.Tone,
                    brandVoice.Persona,
                    brandVoice.ForbiddenTerms.ToArray()),
            seo,
            geo,
            new StrategyConnectionsSlice(
                hasPaid,
                hasOrganic,
                accounts.Select(account => account.Platform).Distinct().ToList()),
            windowStart,
            windowEnd,
            paidMetrics,
            socialMetrics,
            hasPaid);

        return StrategyDossierBuilder.Build(sources);
    }

    private async Task<StrategySiteReportSlice?> ResolveReportAsync(
        Guid workspaceId,
        SiteReportKind reportKind,
        AgentKind agentKind,
        CancellationToken cancellationToken)
    {
        var approved = await _proposals.GetCurrentApprovedByWorkspaceAndKindAsync(
            workspaceId,
            agentKind,
            cancellationToken);
        if (approved is not null && TryReadReportId(approved.PayloadJson, out var approvedReportId))
        {
            var approvedReport = await _reports.GetByIdAsync(approvedReportId, cancellationToken);
            if (approvedReport is not null
                && approvedReport.WorkspaceId == workspaceId
                && approvedReport.Kind == reportKind
                && approvedReport.Status != SiteReportStatus.Discarded)
            {
                return ToReportSlice(approvedReport, approved: true);
            }
        }

        var listed = await _reports.ListByWorkspaceAndKindAsync(workspaceId, reportKind, cancellationToken);
        var latest = listed
            .Where(report => report.Status != SiteReportStatus.Discarded)
            .OrderByDescending(report => report.CreatedAtUtc)
            .ThenByDescending(report => report.Id)
            .FirstOrDefault();
        return latest is null ? null : ToReportSlice(latest, approved: false);
    }

    private async Task<StrategyPaidMetricsSlice> LoadPaidMetricsAsync(
        Guid workspaceId,
        DateTime windowStart,
        DateTime windowEnd,
        CancellationToken cancellationToken)
    {
        var queried = await _bus.QueryAsync(
            new GetCampaignMetricsQuery(workspaceId, windowStart, windowEnd),
            cancellationToken);
        if (queried.IsFailure || queried.Value.Count == 0)
        {
            return new StrategyPaidMetricsSlice([], Spend: null, Clicks: null, Conversions: null, Cpa: null);
        }

        var campaigns = queried.Value
            .GroupBy(metric => metric.CampaignId)
            .Select(group => AggregateCampaign(group.Key, group.ToList()))
            .ToList();

        decimal? spend = campaigns.All(item => item.Spend is null) ? null : campaigns.Sum(item => item.Spend ?? 0);
        long? clicks = campaigns.All(item => item.Clicks is null) ? null : campaigns.Sum(item => item.Clicks ?? 0);
        decimal? conversions = campaigns.All(item => item.Conversions is null)
            ? null
            : campaigns.Sum(item => item.Conversions ?? 0);
        decimal? cpa = conversions is > 0 && spend is not null ? spend / conversions : null;

        return new StrategyPaidMetricsSlice(campaigns, spend, clicks, conversions, cpa);
    }

    private static StrategyPaidCampaignSlice AggregateCampaign(Guid campaignId, IReadOnlyList<CampaignMetricDto> rows)
    {
        var platform = rows[0].Platform;
        decimal? spend = rows.Count == 0 ? null : rows.Sum(row => row.Spend);
        long? clicks = rows.Count == 0 ? null : rows.Sum(row => row.Clicks);
        decimal? conversions = rows.Count == 0 ? null : rows.Sum(row => row.Conversions);
        decimal? cpa = conversions is > 0 && spend is not null ? spend / conversions : null;
        return new StrategyPaidCampaignSlice(campaignId, platform, spend, clicks, conversions, cpa);
    }

    private static StrategyDossierSlice ToDossierSlice(ClientDossier dossier) =>
        new(
            dossier.Id,
            dossier.WorkspaceId,
            dossier.Version,
            dossier.SiteUrl,
            dossier.Offer,
            dossier.Icp,
            dossier.MonthlyMediaBudget,
            dossier.Channels.ToArray(),
            dossier.Market.Country,
            dossier.Market.City,
            dossier.Restrictions.ForbiddenTerms.ToArray(),
            dossier.Restrictions.Competitors.ToArray(),
            dossier.Restrictions.DisallowedClaims.ToArray());

    private static StrategySiteReportSlice ToReportSlice(SiteReport report, bool approved) =>
        new(
            report.Id,
            report.Kind.ToString(),
            approved,
            report.Findings.Select(finding => new StrategyFindingSlice(
                finding.Code,
                finding.Severity.ToString(),
                finding.Url,
                finding.Evidence,
                finding.Recommendation)).ToList());

    private static bool TryReadReportId(string payloadJson, out Guid reportId)
    {
        reportId = Guid.Empty;
        if (string.IsNullOrWhiteSpace(payloadJson))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(payloadJson);
            if (!document.RootElement.TryGetProperty("reportId", out var element)
                || element.ValueKind != JsonValueKind.String
                || !Guid.TryParse(element.GetString(), out reportId)
                || reportId == Guid.Empty)
            {
                return false;
            }

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
