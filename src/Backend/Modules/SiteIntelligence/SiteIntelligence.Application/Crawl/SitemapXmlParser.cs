using System.Xml;

namespace SiteIntelligence.Application.Crawl;

/// <summary>
/// Parser puro de sitemap.xml. Sem rede. Separa URL do mesmo host e de outro host.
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

        return ReadLocs(xml)
            .Where(uri => string.Equals(uri.Host, host, StringComparison.OrdinalIgnoreCase))
            .Take(maxUrls)
            .ToList();
    }

    /// <summary>
    /// Lê elementos loc cujo host difere do host esperado. XML inválido devolve lista vazia.
    /// </summary>
    /// <param name="xml">Documento sitemap.</param>
    /// <param name="host">Host esperado, comparado sem diferenciar maiúsculas.</param>
    /// <returns>URLs absolutas de outro host, na ordem do arquivo.</returns>
    public static IReadOnlyList<Uri> ParseOffHost(string? xml, string host)
    {
        if (string.IsNullOrWhiteSpace(xml) || string.IsNullOrWhiteSpace(host))
        {
            return [];
        }

        return ReadLocs(xml)
            .Where(uri => !string.Equals(uri.Host, host, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    private static List<Uri> ReadLocs(string xml)
    {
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
                if (Uri.TryCreate(loc, UriKind.Absolute, out var uri))
                {
                    urls.Add(uri);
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
