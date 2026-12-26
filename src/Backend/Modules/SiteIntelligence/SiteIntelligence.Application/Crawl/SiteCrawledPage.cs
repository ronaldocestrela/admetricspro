namespace SiteIntelligence.Application.Crawl;

/// <summary>
/// Página HTML observada pelo coletor, com corpo truncado no teto de bytes.
/// </summary>
/// <param name="Url">URL final após redirects no mesmo host.</param>
/// <param name="StatusCode">Status HTTP da resposta.</param>
/// <param name="ContentType">Content-Type declarado, ou nulo.</param>
/// <param name="Body">Corpo HTML truncado, ou nulo quando não lido.</param>
/// <param name="IsHtml">Indica se o Content-Type é HTML ou XHTML.</param>
public sealed record SiteCrawledPage(
    string Url,
    int StatusCode,
    string? ContentType,
    string? Body,
    bool IsHtml);
