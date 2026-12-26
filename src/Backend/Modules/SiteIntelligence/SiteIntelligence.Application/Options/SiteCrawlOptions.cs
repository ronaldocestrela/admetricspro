using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Options;

/// <summary>
/// Opções do cliente de crawl. Defaults iguais aos tetos de <see cref="SiteIntelligenceLimits"/>.
/// </summary>
public sealed class SiteCrawlOptions
{
    /// <summary>
    /// Nome da seção de configuração.
    /// </summary>
    public const string SectionName = "SiteCrawl";

    /// <summary>
    /// Teto de páginas HTML, incluindo a home.
    /// </summary>
    public int MaxHtmlPages { get; set; } = SiteIntelligenceLimits.MaxHtmlPages;

    /// <summary>
    /// Teto de URLs lidas do sitemap.
    /// </summary>
    public int MaxSitemapUrls { get; set; } = SiteIntelligenceLimits.MaxSitemapUrls;

    /// <summary>
    /// Teto de requests simultâneos.
    /// </summary>
    public int MaxConcurrentRequests { get; set; } = SiteIntelligenceLimits.MaxConcurrentRequests;

    /// <summary>
    /// Timeout de cada request, em segundos.
    /// </summary>
    public int RequestTimeoutSeconds { get; set; } = SiteIntelligenceLimits.RequestTimeoutSeconds;

    /// <summary>
    /// Teto de bytes lidos por resposta.
    /// </summary>
    public int MaxBodyBytes { get; set; } = SiteIntelligenceLimits.MaxBodyBytes;

    /// <summary>
    /// Teto de redirects no mesmo host.
    /// </summary>
    public int MaxRedirects { get; set; } = SiteIntelligenceLimits.MaxRedirects;

    /// <summary>
    /// User-agent enviado em todo request.
    /// </summary>
    public string UserAgent { get; set; } = SiteIntelligenceLimits.CrawlUserAgent;

    /// <summary>
    /// Quando verdadeiro, permite loopback. Usado só no teste de integração local.
    /// </summary>
    public bool AllowLoopback { get; set; }

    /// <summary>
    /// Quando verdadeiro, recusa host cujo DNS aponta para rede privada, link-local ou metadata.
    /// Testes unitários com handler falso desligam esta checagem para não resolver DNS.
    /// </summary>
    public bool EnforcePublicHosts { get; set; } = true;
}
