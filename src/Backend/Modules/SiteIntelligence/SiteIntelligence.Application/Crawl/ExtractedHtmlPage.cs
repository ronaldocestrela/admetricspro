namespace SiteIntelligence.Application.Crawl;

/// <summary>
/// Página HTML já extraída para as regras SEO e GEO. Não carrega o HTML bruto.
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
/// <param name="AuthorName">Nome do autor quando declarado, ou nulo.</param>
/// <param name="HasIdentifiableAuthor">Verdadeiro quando há autor, byline ou organização identificável.</param>
/// <param name="PublishedDate">Data de publicação observada, ou nulo.</param>
/// <param name="HasVisibleDate">Verdadeiro quando há data visível ou datePublished.</param>
/// <param name="LooksLikeArticle">Verdadeiro quando a página parece artigo.</param>
/// <param name="Phones">Telefones observados, preferencialmente só dígitos.</param>
/// <param name="Addresses">Endereços observados no texto ou no JSON-LD.</param>
/// <param name="VisibleBlocks">Blocos de texto visível, na ordem do documento.</param>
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
    bool HasVisibleFaq,
    string? AuthorName = null,
    bool HasIdentifiableAuthor = false,
    string? PublishedDate = null,
    bool HasVisibleDate = false,
    bool LooksLikeArticle = false,
    IReadOnlyList<string>? Phones = null,
    IReadOnlyList<string>? Addresses = null,
    IReadOnlyList<string>? VisibleBlocks = null)
{
    /// <summary>
    /// Telefones observados. Lista vazia quando o extrator não informou.
    /// </summary>
    public IReadOnlyList<string> Phones { get; init; } = Phones ?? [];

    /// <summary>
    /// Endereços observados. Lista vazia quando o extrator não informou.
    /// </summary>
    public IReadOnlyList<string> Addresses { get; init; } = Addresses ?? [];

    /// <summary>
    /// Blocos de texto visível. Lista vazia quando o extrator não informou.
    /// </summary>
    public IReadOnlyList<string> VisibleBlocks { get; init; } = VisibleBlocks ?? [];
}
