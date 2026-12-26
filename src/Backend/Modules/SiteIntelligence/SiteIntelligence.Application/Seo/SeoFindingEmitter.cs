using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Seo;

/// <summary>
/// Cria achados SEO e omite os que a fábrica recusar, sem lançar.
/// </summary>
internal static class SeoFindingEmitter
{
    /// <summary>
    /// Tenta criar o achado e acrescentá-lo à lista.
    /// </summary>
    public static void Add(
        List<SiteFinding> findings,
        string code,
        SiteFindingSeverity severity,
        string? url,
        string evidence,
        string recommendation)
    {
        var created = SiteFinding.Create(code, severity, url, Truncate(evidence), recommendation);
        if (created.IsSuccess)
        {
            findings.Add(created.Value);
        }
    }

    /// <summary>
    /// Indica se a página HTML 2xx entra nas regras de conteúdo.
    /// </summary>
    public static bool IsAuditable(ExtractedHtmlPage page) =>
        page.IsHtml && page.StatusCode is >= 200 and <= 299;

    /// <summary>
    /// Compara duas URLs ignorando barra final e caixa do host.
    /// </summary>
    public static bool SameUrl(string? left, string? right)
    {
        if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right))
        {
            return false;
        }

        if (!Uri.TryCreate(left, UriKind.Absolute, out var leftUri)
            || !Uri.TryCreate(right, UriKind.Absolute, out var rightUri))
        {
            return string.Equals(left.TrimEnd('/'), right.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);
        }

        return string.Equals(leftUri.Host, rightUri.Host, StringComparison.OrdinalIgnoreCase)
            && string.Equals(NormalizePath(leftUri), NormalizePath(rightUri), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Normaliza URL para chave de status coletado.
    /// </summary>
    public static string UrlKey(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return url.TrimEnd('/');
        }

        return $"{uri.Scheme}://{uri.Host}{NormalizePath(uri)}{uri.Query}".ToLowerInvariant();
    }

    private static string NormalizePath(Uri uri)
    {
        var path = uri.AbsolutePath;
        if (string.IsNullOrEmpty(path) || path == "/")
        {
            return "/";
        }

        return path.TrimEnd('/');
    }

    private static string Truncate(string evidence)
    {
        var trimmed = evidence.Trim();
        return trimmed.Length <= SiteIntelligenceLimits.MaxEvidenceLength
            ? trimmed
            : trimmed[..SiteIntelligenceLimits.MaxEvidenceLength];
    }
}
