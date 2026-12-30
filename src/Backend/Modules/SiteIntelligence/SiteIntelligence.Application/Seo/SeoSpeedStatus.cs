namespace SiteIntelligence.Application.Seo;

/// <summary>
/// Estado da seção de velocidade do relatório SEO.
/// </summary>
public enum SeoSpeedStatus
{
    /// <summary>
    /// LCP, INP e CLS foram medidos.
    /// </summary>
    Measured = 1,

    /// <summary>
    /// A velocidade não foi medida.
    /// </summary>
    NotMeasured = 2,
}
