using Agents.Domain.Dossiers;
using Agents.Domain.Runs;

namespace Agents.Domain.Paid;

/// <summary>
/// Relaciona o kind pago à rede do dossiê e à plataforma da conta conectada.
/// </summary>
public static class PaidAgentKinds
{
    /// <summary>
    /// Indica se o kind é um especialista de mídia paga.
    /// </summary>
    /// <param name="kind">Kind da proposta ou da corrida.</param>
    /// <returns><c>true</c> para os quatro kinds pagos.</returns>
    public static bool IsPaid(AgentKind kind) =>
        kind is AgentKind.PaidMeta or AgentKind.PaidGoogle or AgentKind.PaidTikTok or AgentKind.PaidBing;

    /// <summary>
    /// Obtém o canal pago correspondente ao kind.
    /// </summary>
    /// <param name="kind">Kind pago.</param>
    /// <returns>O canal, ou nulo se o kind não for pago.</returns>
    public static AcquisitionChannel? NetworkOf(AgentKind kind) =>
        kind switch
        {
            AgentKind.PaidMeta => AcquisitionChannel.MetaAds,
            AgentKind.PaidGoogle => AcquisitionChannel.GoogleAds,
            AgentKind.PaidTikTok => AcquisitionChannel.TikTokAds,
            AgentKind.PaidBing => AcquisitionChannel.MicrosoftAds,
            _ => null,
        };

    /// <summary>
    /// Nome da plataforma na conta conectada. Microsoft Advertising permanece <c>BingAds</c>.
    /// </summary>
    /// <param name="network">Canal pago do dossiê.</param>
    /// <returns>O nome da plataforma ou nulo se o canal não for pago.</returns>
    public static string? ConnectedPlatformOf(AcquisitionChannel network) =>
        network switch
        {
            AcquisitionChannel.MetaAds => "MetaAds",
            AcquisitionChannel.GoogleAds => "GoogleAds",
            AcquisitionChannel.TikTokAds => "TikTokAds",
            AcquisitionChannel.MicrosoftAds => "BingAds",
            _ => null,
        };
}
