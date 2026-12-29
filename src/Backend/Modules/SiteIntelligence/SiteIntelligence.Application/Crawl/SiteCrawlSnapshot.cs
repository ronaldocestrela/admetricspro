using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Crawl;

/// <summary>
/// Resultado de um crawl limitado. Os metadados ficam no SQL; o JSON das páginas fica no object storage.
/// </summary>
/// <param name="SeedUrl">URL semente usada na coleta.</param>
/// <param name="Pages">Páginas HTML coletadas, até o teto.</param>
/// <param name="RobotsTxt">Corpo de robots.txt quando baixado com sucesso.</param>
/// <param name="SitemapXml">Corpo de sitemap.xml quando baixado com sucesso.</param>
/// <param name="Findings">Achados de coleta: robots, HTTP e teto.</param>
/// <param name="PagesCrawled">Quantidade de páginas HTML contabilizadas.</param>
/// <param name="LimitReached">Verdadeiro quando o teto de páginas interrompeu a amostra.</param>
/// <param name="LlmsTxt">Corpo de llms.txt quando baixado com sucesso. Nulo quando ausente, 404 ou bloqueado.</param>
public sealed record SiteCrawlSnapshot(
    string SeedUrl,
    IReadOnlyList<SiteCrawledPage> Pages,
    string? RobotsTxt,
    string? SitemapXml,
    IReadOnlyList<SiteFinding> Findings,
    int PagesCrawled,
    bool LimitReached,
    string? LlmsTxt = null);
