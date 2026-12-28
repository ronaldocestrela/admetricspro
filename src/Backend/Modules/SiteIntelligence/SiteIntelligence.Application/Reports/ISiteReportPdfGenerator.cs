using BuildingBlocks.Domain.Primitives;

namespace SiteIntelligence.Application.Reports;

/// <summary>
/// Porta que renderiza o PDF do relatório de site a partir do modelo de leitura.
/// </summary>
public interface ISiteReportPdfGenerator
{
    /// <summary>
    /// Gera os bytes do PDF.
    /// </summary>
    /// <param name="model">Modelo sem HTML do crawl.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Bytes com cabeçalho PDF ou <c>Site.PdfRenderFailed</c>.</returns>
    Task<Result<byte[]>> GenerateAsync(SiteReportPdfModel model, CancellationToken cancellationToken = default);
}
