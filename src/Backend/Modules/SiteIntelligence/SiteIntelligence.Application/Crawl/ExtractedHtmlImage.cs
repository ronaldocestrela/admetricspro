namespace SiteIntelligence.Application.Crawl;

/// <summary>
/// Imagem observada no HTML extraído.
/// </summary>
/// <param name="Src">URL ou caminho declarado no atributo src, ou nulo.</param>
/// <param name="HasAlt">Verdadeiro quando o atributo alt está presente, inclusive vazio.</param>
/// <param name="Alt">Valor do atributo alt, ou nulo quando o atributo falta.</param>
public sealed record ExtractedHtmlImage(
    string? Src,
    bool HasAlt,
    string? Alt);
