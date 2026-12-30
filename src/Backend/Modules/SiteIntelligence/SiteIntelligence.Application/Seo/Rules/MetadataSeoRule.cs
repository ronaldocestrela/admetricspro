using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Seo.Rules;

/// <summary>
/// Regras de metadados: title, meta description e h1.
/// </summary>
public sealed class MetadataSeoRule
{
    /// <summary>
    /// Avalia title, description e h1 nas páginas HTML 2xx da amostra.
    /// </summary>
    /// <param name="input">Snapshot, páginas extraídas e contexto.</param>
    /// <returns>Achados de metadados.</returns>
    public IReadOnlyList<SiteFinding> Evaluate(SeoRuleInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var findings = new List<SiteFinding>();
        var pages = input.Pages.Where(SeoFindingEmitter.IsAuditable).ToList();

        foreach (var page in pages)
        {
            EvaluateTitle(page, findings);
            EvaluateDescription(page, findings);
            EvaluateH1(page, findings);
        }

        EmitDuplicates(
            pages,
            page => page.Title,
            SeoFindingCodes.TitleDuplicate,
            "O title se repete em outra página da amostra.",
            "Definir um title único para cada URL.",
            findings);
        EmitDuplicates(
            pages,
            page => page.MetaDescription,
            SeoFindingCodes.MetaDescriptionDuplicate,
            "A meta description se repete em outra página da amostra.",
            "Definir uma meta description única para cada URL.",
            findings);

        return findings;
    }

    private static void EvaluateTitle(ExtractedHtmlPage page, List<SiteFinding> findings)
    {
        if (string.IsNullOrWhiteSpace(page.Title))
        {
            SeoFindingEmitter.Add(
                findings,
                SeoFindingCodes.TitleMissing,
                SiteFindingSeverity.High,
                page.Url,
                "A página não declara a tag title.",
                "Incluir um title único com até 60 caracteres.");
            return;
        }

        if (page.Title.Length > SiteIntelligenceLimits.MaxTitleLength)
        {
            SeoFindingEmitter.Add(
                findings,
                SeoFindingCodes.TitleTooLong,
                SiteFindingSeverity.Low,
                page.Url,
                $"O title tem {page.Title.Length} caracteres.",
                "Encurtar o title para no máximo 60 caracteres.");
        }
    }

    private static void EvaluateDescription(ExtractedHtmlPage page, List<SiteFinding> findings)
    {
        if (string.IsNullOrWhiteSpace(page.MetaDescription))
        {
            SeoFindingEmitter.Add(
                findings,
                SeoFindingCodes.MetaDescriptionMissing,
                SiteFindingSeverity.Medium,
                page.Url,
                "A página não declara meta description.",
                "Incluir uma meta description única com até 160 caracteres.");
            return;
        }

        if (page.MetaDescription.Length > SiteIntelligenceLimits.MaxMetaDescriptionLength)
        {
            SeoFindingEmitter.Add(
                findings,
                SeoFindingCodes.MetaDescriptionTooLong,
                SiteFindingSeverity.Low,
                page.Url,
                $"A meta description tem {page.MetaDescription.Length} caracteres.",
                "Encurtar a meta description para no máximo 160 caracteres.");
        }
    }

    private static void EvaluateH1(ExtractedHtmlPage page, List<SiteFinding> findings)
    {
        if (page.H1Texts.Count == 0)
        {
            SeoFindingEmitter.Add(
                findings,
                SeoFindingCodes.H1Missing,
                SiteFindingSeverity.High,
                page.Url,
                "A página não declara h1.",
                "Incluir um único h1 que descreva o conteúdo principal.");
            return;
        }

        if (page.H1Texts.Count > 1)
        {
            SeoFindingEmitter.Add(
                findings,
                SeoFindingCodes.H1Multiple,
                SiteFindingSeverity.Medium,
                page.Url,
                $"A página declara {page.H1Texts.Count} elementos h1.",
                "Manter um único h1 na página.");
        }
    }

    private static void EmitDuplicates(
        IReadOnlyList<ExtractedHtmlPage> pages,
        Func<ExtractedHtmlPage, string?> selector,
        string code,
        string evidence,
        string recommendation,
        List<SiteFinding> findings)
    {
        var groups = pages
            .Select(page => (Page: page, Value: selector(page)?.Trim()))
            .Where(item => !string.IsNullOrWhiteSpace(item.Value))
            .GroupBy(item => item.Value!, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1);

        foreach (var group in groups)
        {
            foreach (var item in group)
            {
                SeoFindingEmitter.Add(
                    findings,
                    code,
                    SiteFindingSeverity.Medium,
                    item.Page.Url,
                    evidence,
                    recommendation);
            }
        }
    }
}
