namespace SiteIntelligence.Application.Seo;

/// <summary>
/// Seção de velocidade da avaliação SEO.
/// </summary>
/// <param name="Status">Measured ou NotMeasured.</param>
/// <param name="Reason">Motivo quando NotMeasured.</param>
/// <param name="Metrics">Métricas quando Measured; nulo caso contrário.</param>
public sealed record SeoSpeedSection(
    SeoSpeedStatus Status,
    SeoSpeedNotMeasuredReason Reason,
    PageSpeedMetrics? Metrics)
{
    /// <summary>
    /// Cria a seção medida.
    /// </summary>
    public static SeoSpeedSection Measured(PageSpeedMetrics metrics) =>
        new(SeoSpeedStatus.Measured, SeoSpeedNotMeasuredReason.None, metrics);

    /// <summary>
    /// Cria a seção não medida.
    /// </summary>
    public static SeoSpeedSection NotMeasured(SeoSpeedNotMeasuredReason reason) =>
        new(SeoSpeedStatus.NotMeasured, reason, null);
}
