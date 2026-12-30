using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Seo.Rules;

/// <summary>
/// Regras de dados estruturados: JSON-LD na home, nome da organização e FAQ.
/// </summary>
public sealed class StructuredDataSeoRule
{
    /// <summary>
    /// Avalia JSON-LD da home, alinhamento de nome e FAQ visível.
    /// </summary>
    /// <param name="input">Snapshot, páginas extraídas e contexto.</param>
    /// <returns>Achados de dados estruturados.</returns>
    public IReadOnlyList<SiteFinding> Evaluate(SeoRuleInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var findings = new List<SiteFinding>();
        var home = input.Pages.FirstOrDefault(page =>
            SeoFindingEmitter.IsAuditable(page)
            && SeoFindingEmitter.SameUrl(page.Url, input.Snapshot.SeedUrl));

        if (home is not null && home.JsonLdDocuments.Count == 0)
        {
            SeoFindingEmitter.Add(
                findings,
                SeoFindingCodes.JsonLdMissingOnHome,
                SiteFindingSeverity.Medium,
                home.Url,
                "A home não declara JSON-LD.",
                "Incluir JSON-LD Organization ou LocalBusiness na página inicial.");
        }

        EvaluateOrganizationName(input, findings);

        foreach (var page in input.Pages.Where(SeoFindingEmitter.IsAuditable))
        {
            if (!page.HasVisibleFaq || JsonLdInspector.HasType(page.JsonLdDocuments, "FAQPage"))
            {
                continue;
            }

            SeoFindingEmitter.Add(
                findings,
                SeoFindingCodes.FaqWithoutSchema,
                SiteFindingSeverity.Medium,
                page.Url,
                "Há FAQ visível sem JSON-LD FAQPage.",
                "Marcar o bloco de perguntas com schema FAQPage.");
        }

        return findings;
    }

    private static void EvaluateOrganizationName(SeoRuleInput input, List<SiteFinding> findings)
    {
        if (string.IsNullOrWhiteSpace(input.Context.WorkspaceName))
        {
            return;
        }

        foreach (var page in input.Pages.Where(SeoFindingEmitter.IsAuditable))
        {
            var declared = JsonLdInspector.ReadOrganizationName(page.JsonLdDocuments);
            if (declared is null)
            {
                continue;
            }

            if (string.Equals(declared, input.Context.WorkspaceName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var evidence = declared.Length == 0
                ? "Organization ou LocalBusiness sem name alinhado ao workspace."
                : $"O JSON-LD declara name '{declared}', diferente do workspace.";
            SeoFindingEmitter.Add(
                findings,
                SeoFindingCodes.OrganizationNameMismatch,
                SiteFindingSeverity.Medium,
                page.Url,
                evidence,
                "Alinhar o name do JSON-LD ao nome do workspace.");
        }
    }
}
