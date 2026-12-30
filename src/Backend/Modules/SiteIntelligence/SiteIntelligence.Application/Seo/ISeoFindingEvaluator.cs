using BuildingBlocks.Domain.Primitives;
using SiteIntelligence.Application.Crawl;

namespace SiteIntelligence.Application.Seo;

/// <summary>
/// Avalia um snapshot de crawl com as regras SEO e a medição opcional de velocidade.
/// </summary>
public interface ISeoFindingEvaluator
{
    /// <summary>
    /// Extrai o HTML, aplica as regras e mede velocidade quando houver chave.
    /// </summary>
    /// <param name="snapshot">Snapshot do crawl limitado.</param>
    /// <param name="context">Contexto da oferta, workspace e teto de texto.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Achados e seção de velocidade, ou falha de validação.</returns>
    Task<Result<SeoEvaluationResult>> EvaluateAsync(
        SiteCrawlSnapshot snapshot,
        SeoRuleContext context,
        CancellationToken cancellationToken = default);
}
