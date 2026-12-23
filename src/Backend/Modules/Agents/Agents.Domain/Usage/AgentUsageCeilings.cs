namespace Agents.Domain.Usage;

/// <summary>
/// Tetos mensais injetados pelo host a partir do plano do tenant.
/// </summary>
/// <param name="MonthlyLanguageTokens">Teto de tokens.</param>
/// <param name="MonthlyImages">Teto de imagens.</param>
/// <param name="MonthlyVideoSeconds">Teto de segundos de vídeo.</param>
/// <param name="MonthlySiteCrawls">Teto de crawls.</param>
public sealed record AgentUsageCeilings(
    int MonthlyLanguageTokens,
    int MonthlyImages,
    int MonthlyVideoSeconds,
    int MonthlySiteCrawls)
{
    /// <summary>
    /// Devolve o teto da classe informada.
    /// </summary>
    /// <param name="usageClass">Classe de uso.</param>
    /// <returns>Teto mensal da classe.</returns>
    public int For(AgentUsageClass usageClass) => usageClass switch
    {
        AgentUsageClass.LanguageTokens => MonthlyLanguageTokens,
        AgentUsageClass.Image => MonthlyImages,
        AgentUsageClass.VideoSeconds => MonthlyVideoSeconds,
        AgentUsageClass.SiteCrawl => MonthlySiteCrawls,
        _ => 0,
    };
}
