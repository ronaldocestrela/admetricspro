using System.Xml;

namespace SiteIntelligence.Infrastructure.Crawl;

/// <summary>
/// Parser puro de sitemap.xml. Sem rede. Descarta URL de outro host e respeita o teto.
/// </summary>
public static class SitemapXmlParser
{
    /// <summary>
    /// Lê elementos loc do mesmo host, até <paramref name="maxUrls"/>. XML inválido devolve lista vazia.
    /// </summary>
    /// <param name="xml">Documento sitemap.</param>
    /// <param name="host">Host esperado, comparado sem diferenciar maiúsculas.</param>
    /// <param name="maxUrls">Teto de URLs devolvidas.</param>
    /// <returns>URLs absolutas do mesmo host, na ordem do arquivo.</returns>
    public static IReadOnlyList<Uri> ParseSameHost(string? xml, string host, int maxUrls)
    {
        if (string.IsNullOrWhiteSpace(xml) || string.IsNullOrWhiteSpace(host) || maxUrls <= 0)
        {
            return [];
        }

        var urls = new List<Uri>();
        try
        {
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                IgnoreComments = true,
                IgnoreWhitespace = true,
            };

            using var reader = XmlReader.Create(new StringReader(xml), settings);
            while (reader.Read())
            {
                if (reader.NodeType != XmlNodeType.Element
                    || !reader.LocalName.Equals("loc", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var loc = reader.ReadElementContentAsString().Trim();
                if (!Uri.TryCreate(loc, UriKind.Absolute, out var uri))
                {
                    continue;
                }

                if (!string.Equals(uri.Host, host, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                urls.Add(uri);
                if (urls.Count >= maxUrls)
                {
                    break;
                }
            }
        }
        catch (XmlException)
        {
            return [];
        }

        return urls;
    }
}
