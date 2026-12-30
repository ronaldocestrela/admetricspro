using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Seo;

/// <summary>
/// Contexto das regras SEO. A página de oferta padrão é a URL semente.
/// </summary>
/// <param name="OfferPageUrl">URL da página de oferta.</param>
/// <param name="WorkspaceName">Nome do workspace quando o host o informar; nulo omite a regra de JSON-LD.</param>
/// <param name="MinVisibleTextChars">Mínimo de caracteres visíveis na página de oferta.</param>
public sealed record SeoRuleContext(
    string OfferPageUrl,
    string? WorkspaceName,
    int MinVisibleTextChars)
{
    /// <summary>
    /// Cria o contexto padrão a partir da URL semente.
    /// </summary>
    /// <param name="seedUrl">URL semente do crawl.</param>
    /// <param name="workspaceName">Nome opcional do workspace.</param>
    /// <param name="minVisibleTextChars">Mínimo de texto visível; padrão 300.</param>
    /// <returns>O contexto das regras.</returns>
    public static SeoRuleContext FromSeed(
        string seedUrl,
        string? workspaceName = null,
        int minVisibleTextChars = SiteIntelligenceLimits.DefaultMinVisibleTextChars) =>
        new(seedUrl, string.IsNullOrWhiteSpace(workspaceName) ? null : workspaceName.Trim(), minVisibleTextChars);
}
