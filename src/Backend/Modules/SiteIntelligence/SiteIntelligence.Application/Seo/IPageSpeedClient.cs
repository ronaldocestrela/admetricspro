using BuildingBlocks.Domain.Primitives;

namespace SiteIntelligence.Application.Seo;

/// <summary>
/// Porta opcional de Core Web Vitals. Sem chave a avaliação marca NotMeasured.
/// </summary>
public interface IPageSpeedClient
{
    /// <summary>
    /// Indica se a chave do provedor está configurada.
    /// </summary>
    bool IsConfigured { get; }

    /// <summary>
    /// Mede LCP, INP e CLS da URL. Falha do provedor devolve Result de falha, sem lançar.
    /// </summary>
    /// <param name="pageUrl">URL absoluta da página medida.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>As métricas ou falha estável do provedor.</returns>
    Task<Result<PageSpeedMetrics>> MeasureAsync(Uri pageUrl, CancellationToken cancellationToken = default);
}
