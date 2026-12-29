using System.Globalization;
using System.Text;
using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Geo;

/// <summary>
/// Cria achados GEO e omite os que a fábrica recusar, sem lançar.
/// </summary>
internal static class GeoFindingEmitter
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
    /// Localiza a página de oferta auditável no input.
    /// </summary>
    public static ExtractedHtmlPage? FindOfferPage(GeoRuleInput input) =>
        input.Pages.FirstOrDefault(page =>
            IsAuditable(page) && SameUrl(page.Url, input.Context.OfferPageUrl));

    /// <summary>
    /// Normaliza texto para comparação: minúsculas, sem acento e espaços colapsados.
    /// </summary>
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var formD = value.Trim().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(formD.Length);
        foreach (var ch in formD)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            builder.Append(char.IsWhiteSpace(ch) ? ' ' : char.ToLowerInvariant(ch));
        }

        return string.Join(' ', builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>
    /// Indica se dois rótulos de marca são compatíveis por igualdade ou contenção.
    /// </summary>
    public static bool BrandsCompatible(string? left, string? right)
    {
        var a = Normalize(left);
        var b = Normalize(right);
        if (a.Length == 0 || b.Length == 0)
        {
            return true;
        }

        return a == b || a.Contains(b, StringComparison.Ordinal) || b.Contains(a, StringComparison.Ordinal);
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
