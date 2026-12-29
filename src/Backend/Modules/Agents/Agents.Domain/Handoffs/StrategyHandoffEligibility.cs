using Agents.Domain.Dossiers;
using Agents.Domain.Runs;
using Agents.Domain.Strategy;

namespace Agents.Domain.Handoffs;

/// <summary>
/// Destinos que a estratégia aprovada autoriza, a partir do dossiê vigente e do papel de cada canal no mix.
/// </summary>
public static class StrategyHandoffEligibility
{
    /// <summary>
    /// Resolve os destinos da estratégia. <see cref="AgentKind.SocialIdeation"/> entra sempre.
    /// Cada kind pago entra só quando o canal Ads correspondente está no dossiê e o mix aprovado
    /// marca esse canal com papel <see cref="StrategyChannelRole.Paid"/> ou <see cref="StrategyChannelRole.Both"/>.
    /// </summary>
    /// <param name="dossier">Dossiê vigente do mesmo workspace da estratégia.</param>
    /// <param name="strategy">Documento <c>agents.strategy.v1</c> da proposta aprovada.</param>
    /// <returns>Destinos na ordem <c>SocialIdeation</c>, <c>PaidMeta</c>, <c>PaidGoogle</c>, <c>PaidTikTok</c>, <c>PaidBing</c>.</returns>
    public static IReadOnlyList<AgentKind> Resolve(ClientDossier dossier, DigitalStrategyDocument strategy)
    {
        ArgumentNullException.ThrowIfNull(dossier);
        ArgumentNullException.ThrowIfNull(strategy);

        var destinations = new List<AgentKind> { AgentKind.SocialIdeation };
        TryAddPaid(destinations, dossier, strategy, AcquisitionChannel.MetaAds, AgentKind.PaidMeta);
        TryAddPaid(destinations, dossier, strategy, AcquisitionChannel.GoogleAds, AgentKind.PaidGoogle);
        TryAddPaid(destinations, dossier, strategy, AcquisitionChannel.TikTokAds, AgentKind.PaidTikTok);
        TryAddPaid(destinations, dossier, strategy, AcquisitionChannel.MicrosoftAds, AgentKind.PaidBing);
        return destinations;
    }

    /// <summary>
    /// Indica se o kind exige handoff vigente para enfileirar uma corrida nova.
    /// </summary>
    /// <param name="kind">Tipo de agente da corrida.</param>
    /// <returns><c>true</c> para <see cref="AgentKind.SocialIdeation"/> e para os kinds pagos desta fase.</returns>
    public static bool RequiresCurrentHandoff(AgentKind kind) =>
        kind is AgentKind.SocialIdeation
            or AgentKind.PaidMeta
            or AgentKind.PaidGoogle
            or AgentKind.PaidTikTok
            or AgentKind.PaidBing;

    /// <summary>
    /// Inclui o kind pago quando o canal está no dossiê e o mix autoriza mídia paga.
    /// </summary>
    /// <param name="destinations">Lista em construção.</param>
    /// <param name="dossier">Dossiê vigente.</param>
    /// <param name="strategy">Documento aprovado.</param>
    /// <param name="channel">Canal Ads do dossiê.</param>
    /// <param name="paidKind">Kind pago correspondente.</param>
    private static void TryAddPaid(
        List<AgentKind> destinations,
        ClientDossier dossier,
        DigitalStrategyDocument strategy,
        AcquisitionChannel channel,
        AgentKind paidKind)
    {
        if (!dossier.Channels.Contains(channel))
        {
            return;
        }

        var channelName = channel.ToString();
        var item = strategy.ChannelMix.FirstOrDefault(mix => mix.Channel == channelName);
        if (item is null)
        {
            return;
        }

        if (item.Role is StrategyChannelRole.Paid or StrategyChannelRole.Both)
        {
            destinations.Add(paidKind);
        }
    }
}
