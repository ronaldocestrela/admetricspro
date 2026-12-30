using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Seo.Rules;

/// <summary>
/// Regras de conteúdo e mídia: alt, link interno quebrado e texto mínimo da oferta.
/// </summary>
public sealed class ContentSeoRule
{
    /// <summary>
    /// Avalia imagens, links internos amostrados e texto visível da página de oferta.
    /// </summary>
    /// <param name="input">Snapshot, páginas extraídas e contexto.</param>
    /// <returns>Achados de conteúdo e mídia.</returns>
    public IReadOnlyList<SiteFinding> Evaluate(SeoRuleInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var findings = new List<SiteFinding>();
        var collectedErrors = CollectErrorUrls(input.Snapshot);

        foreach (var page in input.Pages.Where(SeoFindingEmitter.IsAuditable))
        {
            EvaluateImages(page, findings);
            EvaluateInternalLinks(page, collectedErrors, findings);
        }

        EvaluateOfferText(input, findings);
        return findings;
    }

    private static void EvaluateImages(ExtractedHtmlPage page, List<SiteFinding> findings)
    {
        var missing = page.Images.Count(image => !image.HasAlt);
        if (missing == 0)
        {
            return;
        }

        SeoFindingEmitter.Add(
            findings,
            SeoFindingCodes.ImageAltMissing,
            SiteFindingSeverity.Medium,
            page.Url,
            $"{missing} imagem(ns) sem atributo alt.",
            "Incluir texto alternativo em cada imagem, ou alt vazio se for decorativa.");
    }

    private static void EvaluateInternalLinks(
        ExtractedHtmlPage page,
        HashSet<string> collectedErrors,
        List<SiteFinding> findings)
    {
        foreach (var href in page.InternalHrefs)
        {
            if (!collectedErrors.Contains(SeoFindingEmitter.UrlKey(href)))
            {
                continue;
            }

            SeoFindingEmitter.Add(
                findings,
                SeoFindingCodes.InternalLinkBroken,
                SiteFindingSeverity.High,
                page.Url,
                $"Link interno aponta para URL com erro HTTP coletado: {href}.",
                "Corrigir ou remover o link interno quebrado.");
        }
    }

    private static void EvaluateOfferText(SeoRuleInput input, List<SiteFinding> findings)
    {
        var offer = input.Pages.FirstOrDefault(page =>
            SeoFindingEmitter.IsAuditable(page)
            && SeoFindingEmitter.SameUrl(page.Url, input.Context.OfferPageUrl));
        if (offer is null)
        {
            return;
        }

        var length = offer.VisibleText.Length;
        if (length >= input.Context.MinVisibleTextChars)
        {
            return;
        }

        SeoFindingEmitter.Add(
            findings,
            SeoFindingCodes.OfferTextTooShort,
            SiteFindingSeverity.High,
            offer.Url,
            $"A página de oferta tem {length} caracteres visíveis.",
            $"Ampliar o texto visível da oferta para pelo menos {input.Context.MinVisibleTextChars} caracteres.");
    }

    private static HashSet<string> CollectErrorUrls(SiteCrawlSnapshot snapshot)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var page in snapshot.Pages.Where(page => page.StatusCode is >= 400 and <= 599))
        {
            keys.Add(SeoFindingEmitter.UrlKey(page.Url));
        }

        foreach (var finding in snapshot.Findings.Where(finding =>
                     finding.Code == SiteIntelligenceErrors.HttpError.Code
                     && !string.IsNullOrWhiteSpace(finding.Url)))
        {
            keys.Add(SeoFindingEmitter.UrlKey(finding.Url!));
        }

        return keys;
    }
}
