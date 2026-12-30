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

    /// <summary>
    /// Teto recomendado de caracteres do title.
    /// </summary>
    public const int MaxTitleLength = 60;

    /// <summary>
    /// Teto recomendado de caracteres da meta description.
    /// </summary>
    public const int MaxMetaDescriptionLength = 160;

    /// <summary>
    /// Mínimo padrão de caracteres visíveis na página de oferta.
    /// </summary>
    public const int DefaultMinVisibleTextChars = 300;

    /// <summary>
    /// Limiar de LCP, em milissegundos, acima do qual a métrica é pobre.
    /// </summary>
    public const double PoorLcpMilliseconds = 4000;

    /// <summary>
    /// Limiar de INP, em milissegundos, acima do qual a métrica é pobre.
    /// </summary>
    public const double PoorInpMilliseconds = 500;

    /// <summary>
    /// Limiar de CLS acima do qual a métrica é pobre.
    /// </summary>
    public const double PoorCls = 0.25;

    /// <summary>
    /// Teto de caracteres do sumário da síntese, já aparado.
    /// </summary>
    public const int MaxSummaryLength = 2000;

    /// <summary>
    /// Teto de tokens de linguagem liquidados por uma síntese SEO.
    /// </summary>
    public const int MaxSynthesisLanguageTokens = 8_000;

    /// <summary>
    /// Teto de caracteres da chave do PDF no object storage.
    /// </summary>
    public const int MaxPdfObjectKeyLength = 512;

    /// <summary>
    /// Janela máxima, em horas, para reutilizar o snapshot de crawl no relatório GEO.
    /// </summary>
    public const int CrawlSnapshotReuseHours = 24;
}
