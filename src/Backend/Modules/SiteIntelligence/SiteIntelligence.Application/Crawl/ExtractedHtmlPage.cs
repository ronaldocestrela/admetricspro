namespace SiteIntelligence.Application.Crawl;

/// <summary>
/// Página HTML já extraída para as regras SEO. Não carrega o HTML bruto.
/// </summary>
/// <param name="Url">URL final da página.</param>
/// <param name="StatusCode">Status HTTP coletado.</param>
/// <param name="IsHtml">Indica se o Content-Type era HTML.</param>
/// <param name="Title">Texto do title, ou nulo quando ausente ou em branco.</param>
/// <param name="MetaDescription">Conteúdo da meta description, ou nulo.</param>
/// <param name="CanonicalHref">Canonical absoluto resolvido, ou nulo.</param>
/// <param name="RobotsDirectives">Diretivas de robots em minúsculas, sem duplicata.</param>
/// <param name="HasNoIndex">Verdadeiro quando alguma diretiva é noindex.</param>
/// <param name="H1Texts">Textos dos h1, na ordem do documento.</param>
/// <param name="Images">Imagens encontradas.</param>
/// <param name="InternalHrefs">Links absolutos do mesmo host.</param>
/// <param name="JsonLdDocuments">Blocos JSON-LD, na ordem do documento.</param>
/// <param name="VisibleText">Texto visível, sem script nem style, com espaços colapsados.</param>
/// <param name="HasVisibleFaq">Verdadeiro quando há FAQ visível por texto ou bloco faq.</param>
public sealed record ExtractedHtmlPage(
    string Url,
    int StatusCode,
    bool IsHtml,
    string? Title,
    string? MetaDescription,
    string? CanonicalHref,
    IReadOnlyList<string> RobotsDirectives,
    bool HasNoIndex,
    IReadOnlyList<string> H1Texts,
    IReadOnlyList<ExtractedHtmlImage> Images,
    IReadOnlyList<string> InternalHrefs,
    IReadOnlyList<string> JsonLdDocuments,
    string VisibleText,
    bool HasVisibleFaq);
