using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Geo;

/// <summary>
/// Resultado da avaliação determinística de GEO: achados de coleta e achados Geo.*.
/// </summary>
/// <param name="Findings">Achados de coleta, Geo.* e Seo.FaqWithoutSchema quando aplicável.</param>
public sealed record GeoEvaluationResult(IReadOnlyList<SiteFinding> Findings);
