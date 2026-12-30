using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Seo;

/// <summary>
/// Resultado da avaliação determinística de SEO: achados e seção de velocidade.
/// </summary>
/// <param name="Findings">Achados de coleta e achados Seo.*.</param>
/// <param name="Speed">Seção de velocidade, medida ou NotMeasured.</param>
public sealed record SeoEvaluationResult(
    IReadOnlyList<SiteFinding> Findings,
    SeoSpeedSection Speed);
