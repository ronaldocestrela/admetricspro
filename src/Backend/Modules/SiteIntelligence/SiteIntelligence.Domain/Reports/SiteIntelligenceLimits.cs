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

    /// <summary>
    /// Teto de páginas HTML coletadas, incluindo a home.
    /// </summary>
    public const int MaxHtmlPages = 25;

    /// <summary>
    /// Teto de URLs lidas do sitemap do mesmo host.
    /// </summary>
    public const int MaxSitemapUrls = 25;

    /// <summary>
    /// Teto de requests HTTP simultâneos do coletor.
    /// </summary>
    public const int MaxConcurrentRequests = 2;

    /// <summary>
    /// Timeout padrão de cada request HTTP, em segundos.
    /// </summary>
    public const int RequestTimeoutSeconds = 10;

    /// <summary>
    /// Teto de bytes lidos do corpo de cada resposta.
    /// </summary>
    public const int MaxBodyBytes = 1_048_576;

    /// <summary>
    /// Teto de redirects seguidos no mesmo host.
    /// </summary>
    public const int MaxRedirects = 5;

    /// <summary>
    /// User-agent identificável enviado em todo request do coletor.
    /// </summary>
    public const string CrawlUserAgent = "AdMetricsProSiteAudit";
}
