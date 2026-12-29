using System.Text.Json;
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
    private static readonly Regex PhonePattern = new(
        @"(?:\+?\d{1,3}[\s.-]?)?(?:\(?\d{2}\)?[\s.-]?)?\d{4,5}[\s.-]?\d{4}",
        RegexOptions.Compiled);
    private static readonly Regex VisibleDatePattern = new(
        @"\b(?:\d{4}-\d{2}-\d{2}|\d{1,2}[/-]\d{1,2}[/-]\d{2,4})\b",
        RegexOptions.Compiled);
    private static readonly Regex BylinePattern = new(
        @"\b(?:por|by)\s+[A-ZÁÉÍÓÚÂÊÔÃÕ][\p{L}'-]+(?:\s+[A-ZÁÉÍÓÚÂÊÔÃÕ][\p{L}'-]+)?",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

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
        var authorName = ReadAuthorName(document, jsonLd);
        var hasOrganization = JsonLdHasType(jsonLd, "Organization") || JsonLdHasType(jsonLd, "LocalBusiness");
        var publishedDate = ReadPublishedDate(document, jsonLd);
        var looksLikeArticle = DetectArticle(document, jsonLd, pageUri);
        var phones = CollectPhones(document, jsonLd);
        var addresses = CollectAddresses(document, jsonLd);
        var visibleText = ReadVisibleText(document);
        var hasFaq = DetectVisibleFaq(document, visibleText);
        var visibleBlocks = CollectVisibleBlocks(document);
        var hasByline = BylinePattern.IsMatch(visibleText);
        var hasVisibleDate = !string.IsNullOrWhiteSpace(publishedDate) || VisibleDatePattern.IsMatch(visibleText);
        if (string.IsNullOrWhiteSpace(publishedDate))
        {
            var dateMatch = VisibleDatePattern.Match(visibleText);
            publishedDate = dateMatch.Success ? dateMatch.Value : null;
        }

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
            hasFaq,
            authorName,
            !string.IsNullOrWhiteSpace(authorName) || hasOrganization || hasByline,
            publishedDate,
            hasVisibleDate,
            looksLikeArticle,
            phones,
            addresses,
            visibleBlocks);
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
            false,
            null,
            false,
            null,
            false,
            false,
            [],
            [],
            []);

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

    private static string? ReadAuthorName(IDocument document, IReadOnlyList<string> jsonLd)
    {
        var meta = NullIfBlank(ReadMetaContent(document, "author"));
        if (meta is not null)
        {
            return meta;
        }

        foreach (var anchor in document.QuerySelectorAll("a[rel]"))
        {
            var rel = anchor.GetAttribute("rel") ?? string.Empty;
            if (rel.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Any(token => token.Equals("author", StringComparison.OrdinalIgnoreCase)))
            {
                var text = NullIfBlank(anchor.TextContent);
                if (text is not null)
                {
                    return text;
                }
            }
        }

        foreach (var node in EnumerateJsonLd(jsonLd))
        {
            if (!node.TryGetProperty("author", out var author))
            {
                continue;
            }

            var name = ReadJsonLdName(author);
            if (name is not null)
            {
                return name;
            }
        }

        var byline = document.QuerySelector("[class*='byline'], [id*='byline'], [rel='author']");
        return NullIfBlank(byline?.TextContent);
    }

    private static string? ReadPublishedDate(IDocument document, IReadOnlyList<string> jsonLd)
    {
        foreach (var time in document.QuerySelectorAll("time[datetime]"))
        {
            var datetime = NullIfBlank(time.GetAttribute("datetime"));
            if (datetime is not null)
            {
                return datetime;
            }
        }

        foreach (var node in EnumerateJsonLd(jsonLd))
        {
            if (node.TryGetProperty("datePublished", out var published)
                && published.ValueKind == JsonValueKind.String)
            {
                var value = NullIfBlank(published.GetString());
                if (value is not null)
                {
                    return value;
                }
            }
        }

        return null;
    }

    private static bool DetectArticle(IDocument document, IReadOnlyList<string> jsonLd, Uri pageUri)
    {
        if (document.QuerySelector("article") is not null)
        {
            return true;
        }

        if (JsonLdHasType(jsonLd, "Article")
            || JsonLdHasType(jsonLd, "BlogPosting")
            || JsonLdHasType(jsonLd, "NewsArticle"))
        {
            return true;
        }

        var path = pageUri.AbsolutePath;
        return path.Contains("/blog", StringComparison.OrdinalIgnoreCase)
            || path.Contains("/artigo", StringComparison.OrdinalIgnoreCase)
            || path.Contains("/noticias", StringComparison.OrdinalIgnoreCase);
    }

    private static IReadOnlyList<string> CollectPhones(IDocument document, IReadOnlyList<string> jsonLd)
    {
        var phones = new HashSet<string>(StringComparer.Ordinal);
        foreach (var anchor in document.QuerySelectorAll("a[href]"))
        {
            var href = anchor.GetAttribute("href") ?? string.Empty;
            if (href.StartsWith("tel:", StringComparison.OrdinalIgnoreCase))
            {
                AddPhone(phones, href[4..]);
            }
        }

        foreach (var node in EnumerateJsonLd(jsonLd))
        {
            if (node.TryGetProperty("telephone", out var telephone)
                && telephone.ValueKind == JsonValueKind.String)
            {
                AddPhone(phones, telephone.GetString());
            }
        }

        var visible = document.Body?.TextContent ?? string.Empty;
        foreach (Match match in PhonePattern.Matches(visible))
        {
            AddPhone(phones, match.Value);
        }

        return phones.ToList();
    }

    private static IReadOnlyList<string> CollectAddresses(IDocument document, IReadOnlyList<string> jsonLd)
    {
        var addresses = new List<string>();
        foreach (var address in document.QuerySelectorAll("address"))
        {
            var text = NullIfBlank(address.TextContent);
            if (text is not null)
            {
                addresses.Add(text);
            }
        }

        foreach (var node in EnumerateJsonLd(jsonLd))
        {
            if (!node.TryGetProperty("address", out var address))
            {
                continue;
            }

            if (address.ValueKind == JsonValueKind.String)
            {
                var text = NullIfBlank(address.GetString());
                if (text is not null)
                {
                    addresses.Add(text);
                }
            }
            else if (address.ValueKind == JsonValueKind.Object
                && address.TryGetProperty("streetAddress", out var street)
                && street.ValueKind == JsonValueKind.String)
            {
                var text = NullIfBlank(street.GetString());
                if (text is not null)
                {
                    addresses.Add(text);
                }
            }
        }

        return addresses.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static IReadOnlyList<string> CollectVisibleBlocks(IDocument document)
    {
        var blocks = new List<string>();
        foreach (var element in document.QuerySelectorAll("p, li, blockquote, address, h1, h2, h3, td"))
        {
            var text = NullIfBlank(element.TextContent);
            if (text is not null)
            {
                blocks.Add(text);
            }
        }

        if (blocks.Count == 0)
        {
            var fallback = NullIfBlank(document.Body?.TextContent);
            if (fallback is not null)
            {
                blocks.Add(fallback);
            }
        }

        return blocks;
    }

    private static void AddPhone(HashSet<string> phones, string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return;
        }

        var digits = new string(raw.Where(char.IsDigit).ToArray());
        if (digits.Length >= 8)
        {
            phones.Add(digits);
        }
    }

    private static bool JsonLdHasType(IReadOnlyList<string> documents, string typeName) =>
        EnumerateJsonLd(documents).Any(node => JsonLdTypeMatches(node, typeName));

    private static string? ReadJsonLdName(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.String)
        {
            return NullIfBlank(element.GetString());
        }

        if (element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty("name", out var name)
            && name.ValueKind == JsonValueKind.String)
        {
            return NullIfBlank(name.GetString());
        }

        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                var nested = ReadJsonLdName(item);
                if (nested is not null)
                {
                    return nested;
                }
            }
        }

        return null;
    }

    private static IEnumerable<JsonElement> EnumerateJsonLd(IReadOnlyList<string> documents)
    {
        foreach (var document in documents)
        {
            JsonDocument parsed;
            try
            {
                parsed = JsonDocument.Parse(document);
            }
            catch (JsonException)
            {
                continue;
            }

            using (parsed)
            {
                foreach (var node in WalkJsonLd(parsed.RootElement))
                {
                    yield return node.Clone();
                }
            }
        }
    }

    private static IEnumerable<JsonElement> WalkJsonLd(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                foreach (var nested in WalkJsonLd(item))
                {
                    yield return nested;
                }
            }

            yield break;
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            yield break;
        }

        yield return element;
        if (element.TryGetProperty("@graph", out var graph))
        {
            foreach (var nested in WalkJsonLd(graph))
            {
                yield return nested;
            }
        }
    }

    private static bool JsonLdTypeMatches(JsonElement node, string typeName)
    {
        if (!node.TryGetProperty("@type", out var type))
        {
            return false;
        }

        if (type.ValueKind == JsonValueKind.String)
        {
            return string.Equals(type.GetString(), typeName, StringComparison.OrdinalIgnoreCase);
        }

        if (type.ValueKind == JsonValueKind.Array)
        {
            return type.EnumerateArray().Any(item =>
                item.ValueKind == JsonValueKind.String
                && string.Equals(item.GetString(), typeName, StringComparison.OrdinalIgnoreCase));
        }

        return false;
    }
}
