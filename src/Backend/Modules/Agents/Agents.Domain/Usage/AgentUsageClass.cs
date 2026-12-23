namespace Agents.Domain.Usage;

/// <summary>
/// Classe de unidade contabilizada no ledger mensal dos agentes.
/// </summary>
public enum AgentUsageClass
{
    /// <summary>
    /// Tokens de linguagem consumidos pelo modelo.
    /// </summary>
    LanguageTokens = 1,

    /// <summary>
    /// Imagens geradas.
    /// </summary>
    Image = 2,

    /// <summary>
    /// Segundos de vídeo gerados.
    /// </summary>
    VideoSeconds = 3,

    /// <summary>
    /// Crawls de site.
    /// </summary>
    SiteCrawl = 4,
}
