namespace SiteIntelligence.Domain.Reports;

/// <summary>
/// Estado da seção de velocidade persistida no relatório SEO.
/// </summary>
public enum SiteSpeedStatus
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
