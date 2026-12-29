using Agents.Contracts.Strategy;
using Agents.Domain.Proposals;
using Agents.Domain.Strategy;

namespace Agents.Application.Strategy;

/// <summary>
/// Projeta a proposta vigente e o documento <c>agents.strategy.v1</c> para o contrato público.
/// </summary>
public static class CurrentStrategyDtoMapper
{
    /// <summary>
    /// Converte a vigente e o documento parseado no DTO de Contracts.
    /// </summary>
    /// <param name="proposal">Proposta <c>Strategist</c> aprovada com decisão gravada.</param>
    /// <param name="document">Documento aceito pelo gate.</param>
    /// <returns>DTO sem prompt e sem termos proibidos congelados.</returns>
    public static CurrentStrategyDto ToDto(AgentProposal proposal, DigitalStrategyDocument document)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(proposal.Decision);
        ArgumentNullException.ThrowIfNull(document);

        return new CurrentStrategyDto(
            proposal.Id,
            proposal.WorkspaceId,
            proposal.Version,
            DateTime.SpecifyKind(proposal.Decision.DecidedAtUtc, DateTimeKind.Utc),
            document.SchemaName,
            document.Positioning,
            document.Offer,
            document.Icp,
            new CurrentStrategyMarketDto(document.Market.Country, document.Market.City),
            new CurrentStrategyFunnelDto(
                new CurrentStrategyFunnelStepDto(document.Funnel.Attract.Action),
                new CurrentStrategyFunnelStepDto(document.Funnel.Capture.Action),
                new CurrentStrategyFunnelStepDto(document.Funnel.Convert.Action)),
            [.. document.ChannelMix.Select(item => new CurrentStrategyChannelMixItemDto(
                item.Channel,
                item.Role.ToString(),
                item.Connected,
                item.Active,
                item.PaidSharePercent))],
            document.PaidReserve is null
                ? null
                : new CurrentStrategyPaidReserveDto(document.PaidReserve.Name, document.PaidReserve.Percent),
            new CurrentStrategyMessagesDto(
                document.Messages.Attract,
                document.Messages.Capture,
                document.Messages.Convert),
            [.. document.Kpis.Select(kpi => new CurrentStrategyKpiDto(kpi.Name, kpi.Baseline, kpi.Target))],
            new CurrentStrategyPlanDto(
                [.. document.Plan.D30.Select(item => new CurrentStrategyPlanItemDto(item.Action, item.Owner.ToString()))],
                [.. document.Plan.D60.Select(item => new CurrentStrategyPlanItemDto(item.Action, item.Owner.ToString()))],
                [.. document.Plan.D90.Select(item => new CurrentStrategyPlanItemDto(item.Action, item.Owner.ToString()))]),
            [.. document.Hypotheses.Select(item => new CurrentStrategyHypothesisDto(
                item.Statement,
                item.Channel,
                item.StopCriterion))],
            [.. document.Gaps],
            new CurrentStrategyInputDto(
                document.Input.DossierId,
                document.Input.DossierVersion,
                document.Input.MonthlyMediaBudget,
                [.. document.Input.Channels],
                document.Input.Offer,
                document.Input.Icp,
                new CurrentStrategyMarketDto(document.Input.Market.Country, document.Input.Market.City),
                document.Input.SeoReportId,
                document.Input.GeoReportId,
                document.Input.PaidMetricsPresent,
                document.Input.SocialMetricsPresent,
                [.. document.Input.ConnectedChannels]));
    }
}
