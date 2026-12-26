namespace SiteIntelligence.Application.Seo;

/// <summary>
/// Métricas de laboratório ou campo mapeadas do PageSpeed.
/// </summary>
/// <param name="LcpMilliseconds">Largest Contentful Paint em milissegundos.</param>
/// <param name="InpMilliseconds">Interaction to Next Paint em milissegundos.</param>
/// <param name="Cls">Cumulative Layout Shift.</param>
public sealed record PageSpeedMetrics(
    double LcpMilliseconds,
    double InpMilliseconds,
    double Cls);
