using SiteIntelligence.Application.Seo;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Geo.Rules;

/// <summary>
/// Regras de perguntas frequentes para citabilidade. FAQ sem schema reusa o código SEO.
/// </summary>
public sealed class FaqGeoRule
{
    /// <summary>
    /// Avalia ausência de FAQ na oferta e FAQ visível sem schema.
    /// </summary>
    /// <param name="input">Snapshot, páginas extraídas e contexto.</param>
    /// <returns>Achados de FAQ. Pode incluir Seo.FaqWithoutSchema.</returns>
    public IReadOnlyList<SiteFinding> Evaluate(GeoRuleInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var findings = new List<SiteFinding>();
        var offer = GeoFindingEmitter.FindOfferPage(input);
        if (offer is not null
            && !string.IsNullOrWhiteSpace(input.Context.Offer)
            && !offer.HasVisibleFaq)
        {
            GeoFindingEmitter.Add(
                findings,
                GeoFindingCodes.FaqMissing,
                SiteFindingSeverity.Medium,
                offer.Url,
                "A página de oferta não declara bloco de perguntas frequentes.",
                "Incluir perguntas frequentes visíveis sobre a oferta e o processo de contratação.");
        }

        foreach (var page in input.Pages.Where(GeoFindingEmitter.IsAuditable))
        {
            if (!page.HasVisibleFaq || JsonLdInspector.HasType(page.JsonLdDocuments, "FAQPage"))
            {
                continue;
            }

            GeoFindingEmitter.Add(
                findings,
                SeoFindingCodes.FaqWithoutSchema,
                SiteFindingSeverity.Medium,
                page.Url,
                "Há FAQ visível sem JSON-LD FAQPage.",
                "Marcar o bloco de perguntas com schema FAQPage.");
        }

        return findings;
    }
}
