namespace SiteIntelligence.Domain.Reports;

/// <summary>
/// Tipo de relatório produzido pelo módulo SiteIntelligence.
/// </summary>
public enum SiteReportKind
{
    /// <summary>
    /// Relatório do analista de SEO.
    /// </summary>
    Seo = 1,

    /// <summary>
    /// Relatório do analista de GEO (Generative Engine Optimization).
    /// </summary>
    Geo = 2,
}
