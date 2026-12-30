namespace SiteIntelligence.Application.Crawl;

/// <summary>
/// Porta de extração de HTML. A implementação com parser fica na Infrastructure.
/// </summary>
public interface IHtmlPageExtractor
{
    /// <summary>
    /// Extrai metadados, links, imagens, JSON-LD, texto visível e sinais de citabilidade de uma página coletada.
    /// </summary>
    /// <param name="page">Página do snapshot de crawl.</param>
    /// <returns>A página extraída. Corpo nulo ou HTML inválido devolve campos vazios, sem lançar.</returns>
    ExtractedHtmlPage Extract(SiteCrawledPage page);
}
