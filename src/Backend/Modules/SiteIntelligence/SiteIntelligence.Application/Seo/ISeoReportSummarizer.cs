using BuildingBlocks.Domain.Primitives;

namespace SiteIntelligence.Application.Seo;

/// <summary>
/// Porta da síntese SEO. Recebe só achados e metadados do dossiê.
/// </summary>
public interface ISeoReportSummarizer
{
    /// <summary>
    /// Pede ao modelo o sumário e o plano de ação. Falha devolve Result, sem lançar.
    /// </summary>
    /// <param name="request">Achados e metadados. Sem HTML e sem segredo.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O rascunho da síntese ou <c>Site.SummaryUnavailable</c>.</returns>
    Task<Result<SeoReportSynthesisDraft>> SummarizeAsync(
        SeoReportSummaryRequest request,
        CancellationToken cancellationToken = default);
}
