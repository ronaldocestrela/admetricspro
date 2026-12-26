namespace SiteIntelligence.Domain.Reports;

/// <summary>
/// Tetos do contrato de achado e relatório do site.
/// </summary>
public static class SiteIntelligenceLimits
{
    /// <summary>
    /// Tamanho máximo do código estável do achado, já aparado.
    /// </summary>
    public const int MaxFindingCodeLength = 64;

    /// <summary>
    /// Tamanho máximo da evidência curta, já aparada.
    /// </summary>
    public const int MaxEvidenceLength = 500;

    /// <summary>
    /// Tamanho máximo da recomendação curta, já aparada.
    /// </summary>
    public const int MaxRecommendationLength = 500;

    /// <summary>
    /// Tamanho máximo da URL opcional do achado, já aparada.
    /// </summary>
    public const int MaxUrlLength = 2048;
}
