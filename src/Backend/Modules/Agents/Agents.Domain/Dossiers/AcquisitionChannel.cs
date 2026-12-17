namespace Agents.Domain.Dossiers;

/// <summary>
/// Canal de aquisição que o briefing do cliente autoriza os agentes a considerar.
/// </summary>
public enum AcquisitionChannel
{
    /// <summary>
    /// Instagram orgânico.
    /// </summary>
    OrganicInstagram = 1,

    /// <summary>
    /// Facebook orgânico.
    /// </summary>
    OrganicFacebook = 2,

    /// <summary>
    /// TikTok orgânico.
    /// </summary>
    OrganicTikTok = 3,

    /// <summary>
    /// Meta Ads.
    /// </summary>
    MetaAds = 4,

    /// <summary>
    /// Google Ads.
    /// </summary>
    GoogleAds = 5,

    /// <summary>
    /// TikTok Ads.
    /// </summary>
    TikTokAds = 6,

    /// <summary>
    /// Microsoft Advertising.
    /// </summary>
    MicrosoftAds = 7,
}
