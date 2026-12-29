using SiteIntelligence.Application.Seo;

namespace SiteIntelligence.Application.Geo;

/// <summary>
/// Entrada da síntese GEO: só achados e metadados do dossiê.
/// </summary>
/// <param name="Findings">Achados já calculados.</param>
/// <param name="Offer">Oferta do dossiê, quando o host a informar.</param>
/// <param name="MarketCountry">País da praça, quando o host o informar.</param>
/// <param name="MarketCity">Cidade da praça, quando o host a informar.</param>
public sealed record GeoReportSummaryRequest(
    IReadOnlyList<SeoReportFindingSnapshot> Findings,
    string? Offer,
    string? MarketCountry,
    string? MarketCity);
