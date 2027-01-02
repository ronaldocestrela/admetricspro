using Agents.Domain.Runs;

namespace Agents.Domain.Usage;

/// <summary>
/// Tabela pessimista de reserva por <see cref="AgentKind"/> usada na entrada da corrida.
/// </summary>
public static class AgentUsageReservationTable
{
    /// <summary>
    /// Unidades reservadas para o kind. SEO e GEO reservam crawl e tokens.
    /// </summary>
    /// <param name="kind">Tipo de agente.</param>
    /// <param name="reservedImages">Unidades de imagem a reservar no kind <see cref="AgentKind.ImageGeneration"/>. Nulo reserva uma imagem.</param>
    /// <returns>Linhas de reserva da corrida.</returns>
    public static IReadOnlyList<AgentUsageReservationLine> For(AgentKind kind, int? reservedImages = null) => kind switch
    {
        AgentKind.Seo or AgentKind.Geo =>
        [
            new AgentUsageReservationLine(AgentUsageClass.SiteCrawl, 1),
            new AgentUsageReservationLine(AgentUsageClass.LanguageTokens, 8_000),
        ],
        AgentKind.ImageGeneration =>
        [
            new AgentUsageReservationLine(AgentUsageClass.Image, reservedImages is > 0 ? reservedImages.Value : 1),
        ],
        AgentKind.VideoGeneration =>
        [
            new AgentUsageReservationLine(AgentUsageClass.VideoSeconds, 15),
        ],
        _ =>
        [
            new AgentUsageReservationLine(AgentUsageClass.LanguageTokens, 8_000),
        ],
    };

    /// <summary>
    /// Converte as linhas da tabela no relatório de uso do agente falso.
    /// </summary>
    /// <param name="kind">Tipo de agente.</param>
    /// <returns>Uso igual à reserva pessimista.</returns>
    public static AgentUsageReport ReportFor(AgentKind kind)
    {
        var tokens = 0;
        var images = 0;
        var video = 0;
        var crawls = 0;
        foreach (var line in For(kind))
        {
            switch (line.Class)
            {
                case AgentUsageClass.LanguageTokens:
                    tokens = line.Units;
                    break;
                case AgentUsageClass.Image:
                    images = line.Units;
                    break;
                case AgentUsageClass.VideoSeconds:
                    video = line.Units;
                    break;
                case AgentUsageClass.SiteCrawl:
                    crawls = line.Units;
                    break;
            }
        }

        return new AgentUsageReport(tokens, images, video, crawls);
    }
}
