namespace Agents.Domain.Usage;

/// <summary>
/// Uso efetivo reportado pelo adaptador ao concluir a corrida. Não carrega prompt.
/// </summary>
/// <param name="LanguageTokens">Tokens consumidos.</param>
/// <param name="Images">Imagens geradas.</param>
/// <param name="VideoSeconds">Segundos de vídeo gerados.</param>
/// <param name="SiteCrawls">Crawls realizados.</param>
public sealed record AgentUsageReport(int LanguageTokens, int Images, int VideoSeconds, int SiteCrawls)
{
    /// <summary>
    /// Relatório sem consumo.
    /// </summary>
    public static AgentUsageReport Zero { get; } = new(0, 0, 0, 0);

    /// <summary>
    /// Devolve o uso da classe informada.
    /// </summary>
    /// <param name="usageClass">Classe de uso.</param>
    /// <returns>Unidades reportadas.</returns>
    public int For(AgentUsageClass usageClass) => usageClass switch
    {
        AgentUsageClass.LanguageTokens => LanguageTokens,
        AgentUsageClass.Image => Images,
        AgentUsageClass.VideoSeconds => VideoSeconds,
        AgentUsageClass.SiteCrawl => SiteCrawls,
        _ => 0,
    };
}
