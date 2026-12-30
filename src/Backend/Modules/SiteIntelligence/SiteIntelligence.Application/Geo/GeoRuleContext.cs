namespace SiteIntelligence.Application.Geo;

/// <summary>
/// Contexto das regras GEO. A página de oferta padrão é a URL semente.
/// </summary>
/// <param name="OfferPageUrl">URL da página de oferta.</param>
/// <param name="WorkspaceName">Nome do workspace quando o host o informar; nulo omite a regra de marca.</param>
/// <param name="Offer">Texto da oferta do dossiê. Nulo omite FaqMissing e OfferDefinitionMissing.</param>
public sealed record GeoRuleContext(
    string OfferPageUrl,
    string? WorkspaceName,
    string? Offer)
{
    /// <summary>
    /// Cria o contexto padrão a partir da URL semente.
    /// </summary>
    /// <param name="seedUrl">URL semente do crawl.</param>
    /// <param name="workspaceName">Nome opcional do workspace.</param>
    /// <param name="offer">Oferta opcional do dossiê.</param>
    /// <returns>O contexto das regras.</returns>
    public static GeoRuleContext FromSeed(
        string seedUrl,
        string? workspaceName = null,
        string? offer = null) =>
        new(
            seedUrl,
            string.IsNullOrWhiteSpace(workspaceName) ? null : workspaceName.Trim(),
            string.IsNullOrWhiteSpace(offer) ? null : offer.Trim());
}
