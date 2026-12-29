using BuildingBlocks.Domain.Primitives;
using SiteIntelligence.Application.Crawl;

namespace SiteIntelligence.Application.Geo;

/// <summary>
/// Avalia um snapshot de crawl com as regras determinísticas de GEO.
/// </summary>
public interface IGeoFindingEvaluator
{
    /// <summary>
    /// Extrai o HTML e aplica as regras de citabilidade.
    /// </summary>
    /// <param name="snapshot">Snapshot do crawl limitado.</param>
    /// <param name="context">Contexto da oferta, workspace e marca.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Achados GEO, ou falha de validação.</returns>
    Task<Result<GeoEvaluationResult>> EvaluateAsync(
        SiteCrawlSnapshot snapshot,
        GeoRuleContext context,
        CancellationToken cancellationToken = default);
}
