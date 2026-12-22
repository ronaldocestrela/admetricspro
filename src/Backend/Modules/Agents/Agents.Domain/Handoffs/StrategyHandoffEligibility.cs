using Agents.Domain.Dossiers;
using Agents.Domain.Runs;

namespace Agents.Domain.Handoffs;

/// <summary>
/// Destinos que a estratégia aprovada autoriza, a partir dos canais do dossiê vigente.
/// </summary>
public static class StrategyHandoffEligibility
{
    /// <summary>
    /// Resolve os destinos da estratégia. <see cref="AgentKind.SocialIdeation"/> entra sempre.
    /// Cada kind pago entra só quando o canal Ads correspondente está no dossiê.
    /// </summary>
    /// <param name="dossier">Dossiê vigente do mesmo workspace da estratégia.</param>
    /// <returns>Destinos na ordem <c>SocialIdeation</c>, <c>PaidMeta</c>, <c>PaidGoogle</c>, <c>PaidTikTok</c>, <c>PaidBing</c>.</returns>
    public static IReadOnlyList<AgentKind> Resolve(ClientDossier dossier)
    {
        ArgumentNullException.ThrowIfNull(dossier);

        var destinations = new List<AgentKind> { AgentKind.SocialIdeation };
        var channels = dossier.Channels;

        if (channels.Contains(AcquisitionChannel.MetaAds))
        {
            destinations.Add(AgentKind.PaidMeta);
        }

        if (channels.Contains(AcquisitionChannel.GoogleAds))
        {
            destinations.Add(AgentKind.PaidGoogle);
        }

        if (channels.Contains(AcquisitionChannel.TikTokAds))
        {
            destinations.Add(AgentKind.PaidTikTok);
        }

        if (channels.Contains(AcquisitionChannel.MicrosoftAds))
        {
            destinations.Add(AgentKind.PaidBing);
        }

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
}
