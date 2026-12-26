namespace SiteIntelligence.Infrastructure.Crawl;

/// <summary>
/// Parser puro de robots.txt. Sem rede. Grupo do user-agent prevalece sobre o asterisco.
/// </summary>
public static class RobotsTxtParser
{
    /// <summary>
    /// Indica se o user-agent pode buscar o caminho. Arquivo ausente ou vazio libera tudo.
    /// </summary>
    /// <param name="robotsTxt">Conteúdo de robots.txt, ou nulo.</param>
    /// <param name="userAgent">User-agent do coletor.</param>
    /// <param name="path">Caminho absoluto da URL, começando em barra.</param>
    /// <returns><c>true</c> quando o caminho é permitido.</returns>
    public static bool IsAllowed(string? robotsTxt, string userAgent, string path)
    {
        if (string.IsNullOrWhiteSpace(robotsTxt))
        {
            return true;
        }

        var groups = ParseGroups(robotsTxt);
        var specific = groups.FirstOrDefault(group =>
            group.Agents.Any(agent => string.Equals(agent, userAgent, StringComparison.OrdinalIgnoreCase)));
        var star = groups.FirstOrDefault(group =>
            group.Agents.Any(agent => agent == "*"));
        var chosen = specific ?? star;
        if (chosen is null)
        {
            return true;
        }

        var normalizedPath = string.IsNullOrEmpty(path) ? "/" : path;
        foreach (var rule in chosen.Rules)
        {
            if (rule.Prefix.Length == 0)
            {
                continue;
            }

            if (normalizedPath.StartsWith(rule.Prefix, StringComparison.Ordinal))
            {
                return rule.Allow;
            }
        }

        return true;
    }

    private static List<RobotsGroup> ParseGroups(string robotsTxt)
    {
        var groups = new List<RobotsGroup>();
        RobotsGroup? current = null;
        var lastWasAgent = false;

        foreach (var rawLine in robotsTxt.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = rawLine.Trim();
            var comment = line.IndexOf('#');
            if (comment >= 0)
            {
                line = line[..comment].Trim();
            }

            if (line.Length == 0)
            {
                continue;
            }

            var separator = line.IndexOf(':');
            if (separator <= 0)
            {
                continue;
            }

            var key = line[..separator].Trim();
            var value = line[(separator + 1)..].Trim();

            if (key.Equals("User-agent", StringComparison.OrdinalIgnoreCase))
            {
                if (current is null || !lastWasAgent)
                {
                    current = new RobotsGroup();
                    groups.Add(current);
                }

                current.Agents.Add(value);
                lastWasAgent = true;
                continue;
            }

            lastWasAgent = false;
            if (current is null)
            {
                continue;
            }

            if (key.Equals("Disallow", StringComparison.OrdinalIgnoreCase))
            {
                current.Rules.Add(new RobotsRule(value, Allow: false));
            }
            else if (key.Equals("Allow", StringComparison.OrdinalIgnoreCase))
            {
                current.Rules.Add(new RobotsRule(value, Allow: true));
            }
        }

        return groups;
    }

    private sealed class RobotsGroup
    {
        public List<string> Agents { get; } = [];

        public List<RobotsRule> Rules { get; } = [];
    }

    private readonly record struct RobotsRule(string Prefix, bool Allow);
}
