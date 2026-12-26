using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using SiteIntelligence.Application.Crawl;

namespace SiteIntelligence.Infrastructure.Seo;

/// <summary>
/// Extrator HTML baseado em AngleSharp. Sem rede. HTML inválido devolve campos vazios.
/// </summary>
public sealed class AngleSharpHtmlPageExtractor : IHtmlPageExtractor
{
    private static readonly HtmlParser Parser = new();
    private static readonly Regex Whitespace = new(@"\s+", RegexOptions.Compiled);

    /// <inheritdoc />
    public ExtractedHtmlPage Extract(SiteCrawledPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        if (string.IsNullOrWhiteSpace(page.Body) || !Uri.TryCreate(page.Url, UriKind.Absolute, out var pageUri))
        {
            return Empty(page);
        }

        IDocument document;
        try
        {
            document = Parser.ParseDocument(page.Body);
        }
        catch (Exception)
        {
            return Empty(page);
        }

        var title = NullIfBlank(document.QuerySelector("title")?.TextContent);
        var description = NullIfBlank(ReadMetaContent(document, "description"));
        var canonical = ResolveUrl(pageUri, document.QuerySelector("link[rel~='canonical']")?.GetAttribute("href"));
        var directives = CollectRobotsDirectives(document, page.XRobotsTag);
        var h1Texts = document.QuerySelectorAll("h1")
            .Select(node => Collapse(node.TextContent))
            .Where(text => text.Length > 0)
            .ToList();
        var images = document.QuerySelectorAll("img")
            .Select(ReadImage)
            .ToList();
        var hrefs = CollectInternalHrefs(document, pageUri);
        var jsonLd = document.QuerySelectorAll("script[type='application/ld+json']")
            .Select(node => node.TextContent?.Trim() ?? string.Empty)
            .Where(text => text.Length > 0)
            .ToList();
        var visibleText = ReadVisibleText(document);
        var hasFaq = DetectVisibleFaq(document, visibleText);

        return new ExtractedHtmlPage(
            page.Url,
            page.StatusCode,
            page.IsHtml,
            title,
            description,
            canonical,
            directives,
            directives.Contains("noindex", StringComparer.Ordinal),
            h1Texts,
            images,
            hrefs,
            jsonLd,
            visibleText,
            hasFaq);
    }

    private static ExtractedHtmlPage Empty(SiteCrawledPage page) =>
        new(
            page.Url,
            page.StatusCode,
            page.IsHtml,
            null,
            null,
            null,
            CollectHeaderDirectives(page.XRobotsTag),
            CollectHeaderDirectives(page.XRobotsTag).Contains("noindex", StringComparer.Ordinal),
            [],
            [],
            [],
            [],
            string.Empty,
            false);

    private static string? ReadMetaContent(IDocument document, string name)
    {
        foreach (var meta in document.QuerySelectorAll("meta[name]"))
        {
            if (string.Equals(meta.GetAttribute("name"), name, StringComparison.OrdinalIgnoreCase))
            {
                return meta.GetAttribute("content");
            }
        }

        return null;
    }

    private static IReadOnlyList<string> CollectRobotsDirectives(IDocument document, string? xRobotsTag)
    {
        var directives = new List<string>();
        AddDirectives(directives, ReadMetaContent(document, "robots"));
        AddDirectives(directives, ReadMetaContent(document, "googlebot"));
        AddDirectives(directives, xRobotsTag);
        return directives.Distinct(StringComparer.Ordinal).ToList();
    }

    private static IReadOnlyList<string> CollectHeaderDirectives(string? xRobotsTag)
    {
        var directives = new List<string>();
        AddDirectives(directives, xRobotsTag);
        return directives.Distinct(StringComparer.Ordinal).ToList();
    }

    private static void AddDirectives(List<string> target, string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return;
        }

        foreach (var part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var token = part.ToLowerInvariant();
            if (token.Length > 0)
            {
                target.Add(token);
            }
        }
    }

    private static ExtractedHtmlImage ReadImage(IElement image)
    {
        var hasAlt = image.HasAttribute("alt");
        return new ExtractedHtmlImage(
            NullIfBlank(image.GetAttribute("src")),
            hasAlt,
            hasAlt ? image.GetAttribute("alt") ?? string.Empty : null);
    }

    private static IReadOnlyList<string> CollectInternalHrefs(IDocument document, Uri pageUri)
    {
        var hrefs = new List<string>();
        foreach (var anchor in document.QuerySelectorAll("a[href]"))
        {
            var resolved = ResolveUrl(pageUri, anchor.GetAttribute("href"));
            if (resolved is null || !Uri.TryCreate(resolved, UriKind.Absolute, out var uri))
            {
                continue;
            }

            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!string.Equals(uri.Host, pageUri.Host, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            hrefs.Add(uri.GetLeftPart(UriPartial.Path) + uri.Query);
        }

        return hrefs.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static string ReadVisibleText(IDocument document)
    {
        foreach (var node in document.QuerySelectorAll("script, style, noscript").ToList())
        {
            node.Remove();
        }

        return Collapse(document.Body?.TextContent ?? document.DocumentElement?.TextContent);
    }

    private static bool DetectVisibleFaq(IDocument document, string visibleText)
    {
        if (visibleText.Contains("faq", StringComparison.OrdinalIgnoreCase)
            || visibleText.Contains("perguntas frequentes", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        foreach (var element in document.QuerySelectorAll("[id], [class]"))
        {
            var id = element.GetAttribute("id") ?? string.Empty;
            var cssClass = element.GetAttribute("class") ?? string.Empty;
            if (id.Contains("faq", StringComparison.OrdinalIgnoreCase)
                || cssClass.Contains("faq", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static string? ResolveUrl(Uri pageUri, string? href)
    {
        if (string.IsNullOrWhiteSpace(href))
        {
            return null;
        }

        var trimmed = href.Trim();
        if (trimmed.StartsWith('#')
            || trimmed.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("tel:", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (!Uri.TryCreate(pageUri, trimmed, out var resolved) || !resolved.IsAbsoluteUri)
        {
            return null;
        }

        return resolved.AbsoluteUri;
    }

    private static string? NullIfBlank(string? value)
    {
        var collapsed = Collapse(value);
        return collapsed.Length == 0 ? null : collapsed;
    }

    private static string Collapse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return Whitespace.Replace(value.Trim(), " ");
    }
}
