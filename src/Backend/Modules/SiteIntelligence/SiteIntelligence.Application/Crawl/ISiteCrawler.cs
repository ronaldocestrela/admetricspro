using BuildingBlocks.Domain.Primitives;

namespace SiteIntelligence.Application.Crawl;

/// <summary>
/// Porta de coleta limitada do site. A implementação HTTP fica na Infrastructure.
/// </summary>
public interface ISiteCrawler
{
    /// <summary>
    /// Coleta a home, robots.txt, sitemap.xml, llms.txt e até o teto de URLs do mesmo host.
    /// </summary>
    /// <param name="seedUrl">URL absoluta https da página inicial.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O snapshot da coleta ou falha <c>Site.UrlUnreachable</c> / <c>Site.SeedUrlInvalid</c>.</returns>
    Task<Result<SiteCrawlSnapshot>> CrawlAsync(Uri seedUrl, CancellationToken cancellationToken = default);
}
