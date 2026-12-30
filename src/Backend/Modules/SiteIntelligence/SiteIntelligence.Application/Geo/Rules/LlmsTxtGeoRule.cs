using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Geo.Rules;

/// <summary>
/// Regras de llms.txt: presença na raiz e alinhamento da marca.
/// </summary>
public sealed class LlmsTxtGeoRule
{
    /// <summary>
    /// Avalia o llms.txt do snapshot contra o nome do workspace.
    /// </summary>
    /// <param name="input">Snapshot, páginas extraídas e contexto.</param>
    /// <returns>Achados de llms.txt. Lista vazia quando o arquivo está alinhado.</returns>
    public IReadOnlyList<SiteFinding> Evaluate(GeoRuleInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var findings = new List<SiteFinding>();
        var llmsTxt = input.Snapshot.LlmsTxt;
        var seed = input.Snapshot.SeedUrl;

        if (string.IsNullOrWhiteSpace(llmsTxt))
        {
            GeoFindingEmitter.Add(
                findings,
                GeoFindingCodes.LlmsTxtMissing,
                SiteFindingSeverity.Medium,
                seed,
                "O arquivo llms.txt não foi encontrado na raiz do site.",
                "Publicar llms.txt na raiz descrevendo a marca e a oferta, sem alterar o restante do site por conta própria.");
            return findings;
        }

        if (string.IsNullOrWhiteSpace(input.Context.WorkspaceName))
        {
            return findings;
        }

        var declared = ReadBrandName(llmsTxt);
        if (declared.Length == 0
            || string.Equals(
                GeoFindingEmitter.Normalize(declared),
                GeoFindingEmitter.Normalize(input.Context.WorkspaceName),
                StringComparison.Ordinal))
        {
            return findings;
        }

        GeoFindingEmitter.Add(
            findings,
            GeoFindingCodes.BrandInconsistent,
            SiteFindingSeverity.Medium,
            seed,
            $"O llms.txt declara a marca '{declared}', diferente do workspace.",
            "Alinhar o nome da marca no llms.txt ao nome do workspace.");
        return findings;
    }

    private static string ReadBrandName(string llmsTxt)
    {
        foreach (var raw in llmsTxt.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = raw.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (line.StartsWith('#'))
            {
                return line.TrimStart('#').Trim();
            }

            return line;
        }

        return string.Empty;
    }
}
