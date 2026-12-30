using BuildingBlocks.Domain.Primitives;
using PeachPDF;
using SiteIntelligence.Application.Reports;
using SiteIntelligence.Domain;

namespace SiteIntelligence.Infrastructure.Reports;

/// <summary>
/// Converte o HTML do template do módulo em PDF com PeachPDF, sem Chromium.
/// </summary>
public sealed class PeachPdfSiteReportPdfGenerator : ISiteReportPdfGenerator
{
    /// <inheritdoc />
    public async Task<Result<byte[]>> GenerateAsync(
        SiteReportPdfModel model,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (model is null)
        {
            return Result<byte[]>.Failure(SiteIntelligenceErrors.PdfRenderFailed);
        }

        try
        {
            var html = SiteReportHtmlTemplate.Render(model);
            var generator = new PdfGenerator();
            var config = new PdfGenerateConfig
            {
                PageSize = PageSize.A4,
                PageOrientation = PageOrientation.Portrait,
            };
            var document = await generator.GeneratePdf(html, config);
            await using var stream = new MemoryStream();
            document.Save(stream);
            var bytes = stream.ToArray();
            if (bytes.Length < 4 || bytes[0] != 0x25 || bytes[1] != 0x50 || bytes[2] != 0x44 || bytes[3] != 0x46)
            {
                return Result<byte[]>.Failure(SiteIntelligenceErrors.PdfRenderFailed);
            }

            return Result<byte[]>.Success(bytes);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return Result<byte[]>.Failure(SiteIntelligenceErrors.PdfRenderFailed);
        }
    }
}
