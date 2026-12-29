using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Geo.Rules;

/// <summary>
/// Regras de política de crawlers de IA em robots.txt.
/// </summary>
public sealed class AiCrawlerGeoRule
{
    private static readonly string[] AiCrawlers = ["GPTBot", "Google-Extended", "PerplexityBot", "ClaudeBot"];

    /// <summary>
    /// Avalia se robots.txt bloqueia crawlers de IA na raiz.
    /// </summary>
    /// <param name="input">Snapshot, páginas extraídas e contexto.</param>
    /// <returns>Um achado Info por bot bloqueado.</returns>
    public IReadOnlyList<SiteFinding> Evaluate(GeoRuleInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var findings = new List<SiteFinding>();
        foreach (var bot in AiCrawlers)
        {
            if (RobotsTxtParser.IsAllowed(input.Snapshot.RobotsTxt, bot, "/"))
            {
                continue;
            }

            GeoFindingEmitter.Add(
                findings,
                GeoFindingCodes.AiCrawlerBlocked,
                SiteFindingSeverity.Info,
                input.Snapshot.SeedUrl,
                $"O robots.txt bloqueia o crawler de IA {bot} na raiz.",
                "Decidir conscientemente se este crawler de IA deve acessar o site.");
        }

        return findings;
    }
}
