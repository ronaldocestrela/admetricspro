using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Application.Seo;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Geo.Rules;

/// <summary>
/// Regras de entidade: grafia da marca e consistência de NAP.
/// </summary>
public sealed class EntityGeoRule
{
    /// <summary>
    /// Avalia grafia da marca na home e NAP entre home e contato.
    /// </summary>
    /// <param name="input">Snapshot, páginas extraídas e contexto.</param>
    /// <returns>Achados de entidade.</returns>
    public IReadOnlyList<SiteFinding> Evaluate(GeoRuleInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var findings = new List<SiteFinding>();
        EvaluateBrandSpelling(input, findings);
        EvaluateNap(input, findings);
        return findings;
    }

    private static void EvaluateBrandSpelling(GeoRuleInput input, List<SiteFinding> findings)
    {
        var home = input.Pages.FirstOrDefault(page =>
            GeoFindingEmitter.IsAuditable(page)
            && GeoFindingEmitter.SameUrl(page.Url, input.Snapshot.SeedUrl));
        if (home is null)
        {
            return;
        }

        var labels = new List<string>();
        if (!string.IsNullOrWhiteSpace(home.Title))
        {
            labels.Add(home.Title);
        }

        if (home.H1Texts.Count > 0 && !string.IsNullOrWhiteSpace(home.H1Texts[0]))
        {
            labels.Add(home.H1Texts[0]);
        }

        var jsonName = JsonLdInspector.ReadOrganizationName(home.JsonLdDocuments);
        if (!string.IsNullOrWhiteSpace(jsonName))
        {
            labels.Add(jsonName);
        }

        if (labels.Count < 2)
        {
            return;
        }

        for (var i = 0; i < labels.Count; i++)
        {
            for (var j = i + 1; j < labels.Count; j++)
            {
                if (GeoFindingEmitter.BrandsCompatible(labels[i], labels[j]))
                {
                    continue;
                }

                GeoFindingEmitter.Add(
                    findings,
                    GeoFindingCodes.BrandSpellingDivergent,
                    SiteFindingSeverity.Medium,
                    home.Url,
                    "A grafia da marca diverge entre title, h1 e JSON-LD.",
                    "Usar a mesma grafia da marca no title, no h1 e no JSON-LD.");
                return;
            }
        }
    }

    private static void EvaluateNap(GeoRuleInput input, List<SiteFinding> findings)
    {
        var home = input.Pages.FirstOrDefault(page =>
            GeoFindingEmitter.IsAuditable(page)
            && GeoFindingEmitter.SameUrl(page.Url, input.Snapshot.SeedUrl));
        var contact = input.Pages.FirstOrDefault(page =>
            GeoFindingEmitter.IsAuditable(page) && IsContactUrl(page.Url));
        if (home is null || contact is null)
        {
            return;
        }

        var nameMismatch = NamesDiverge(home, contact);
        var phoneMismatch = SetsDiverge(home.Phones, contact.Phones);
        var addressMismatch = AddressesDiverge(home.Addresses, contact.Addresses);
        if (!nameMismatch && !phoneMismatch && !addressMismatch)
        {
            return;
        }

        GeoFindingEmitter.Add(
            findings,
            GeoFindingCodes.NapInconsistent,
            SiteFindingSeverity.Medium,
            contact.Url,
            "Nome, endereço ou telefone divergem entre a home e a página de contato.",
            "Alinhar nome, endereço e telefone entre a home e a página de contato.");
    }

    private static bool NamesDiverge(ExtractedHtmlPage home, ExtractedHtmlPage contact)
    {
        var homeName = JsonLdInspector.ReadOrganizationName(home.JsonLdDocuments) ?? home.Title;
        var contactName = JsonLdInspector.ReadOrganizationName(contact.JsonLdDocuments) ?? contact.Title;
        if (string.IsNullOrWhiteSpace(homeName) || string.IsNullOrWhiteSpace(contactName))
        {
            return false;
        }

        return !GeoFindingEmitter.BrandsCompatible(homeName, contactName);
    }

    private static bool SetsDiverge(IReadOnlyList<string> left, IReadOnlyList<string> right)
    {
        if (left.Count == 0 || right.Count == 0)
        {
            return false;
        }

        var leftNorm = left.Select(GeoFindingEmitter.Normalize).Where(value => value.Length > 0).ToHashSet(StringComparer.Ordinal);
        var rightNorm = right.Select(GeoFindingEmitter.Normalize).Where(value => value.Length > 0).ToHashSet(StringComparer.Ordinal);
        return leftNorm.Count > 0 && rightNorm.Count > 0 && !leftNorm.Overlaps(rightNorm);
    }

    private static bool AddressesDiverge(IReadOnlyList<string> left, IReadOnlyList<string> right)
    {
        if (left.Count == 0 || right.Count == 0)
        {
            return false;
        }

        foreach (var a in left)
        {
            foreach (var b in right)
            {
                if (GeoFindingEmitter.BrandsCompatible(a, b))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool IsContactUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }

        var path = uri.AbsolutePath;
        return path.Contains("contato", StringComparison.OrdinalIgnoreCase)
            || path.Contains("contact", StringComparison.OrdinalIgnoreCase)
            || path.Contains("fale-conosco", StringComparison.OrdinalIgnoreCase)
            || path.Contains("contact-us", StringComparison.OrdinalIgnoreCase);
    }
}
