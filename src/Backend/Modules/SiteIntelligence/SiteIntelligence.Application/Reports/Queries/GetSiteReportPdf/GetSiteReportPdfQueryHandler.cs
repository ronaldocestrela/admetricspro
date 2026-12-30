using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Storage;
using BuildingBlocks.Domain.Primitives;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Application.Reports.Commands.GenerateSiteReportPdf;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Reports.Queries.GetSiteReportPdf;

/// <summary>
/// Manipulador da consulta <see cref="GetSiteReportPdfQuery"/>.
/// </summary>
public sealed class GetSiteReportPdfQueryHandler : IQueryHandler<GetSiteReportPdfQuery, byte[]>
{
    private readonly ISiteReportRepository _reports;
    private readonly IReportPdfStore _pdfStore;
    private readonly ICommandBus _bus;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="GetSiteReportPdfQueryHandler"/>.
    /// </summary>
    /// <param name="reports">Repositório dos relatórios.</param>
    /// <param name="pdfStore">Porta do bucket de relatórios.</param>
    /// <param name="bus">Barramento para gerar o PDF quando a chave ainda não existe.</param>
    public GetSiteReportPdfQueryHandler(
        ISiteReportRepository reports,
        IReportPdfStore pdfStore,
        ICommandBus bus)
    {
        _reports = reports ?? throw new ArgumentNullException(nameof(reports));
        _pdfStore = pdfStore ?? throw new ArgumentNullException(nameof(pdfStore));
        _bus = bus ?? throw new ArgumentNullException(nameof(bus));
    }

    /// <inheritdoc />
    public async Task<Result<byte[]>> Handle(GetSiteReportPdfQuery request, CancellationToken cancellationToken)
    {
        if (request.WorkspaceId == Guid.Empty)
        {
            return Result<byte[]>.Failure(SiteIntelligenceErrors.WorkspaceRequired);
        }

        if (request.ReportId == Guid.Empty)
        {
            return Result<byte[]>.Failure(SiteIntelligenceErrors.ReportNotFound);
        }

        var report = await LoadVisibleAsync(request, cancellationToken);
        if (report is null)
        {
            return Result<byte[]>.Failure(SiteIntelligenceErrors.ReportNotFound);
        }

        if (string.IsNullOrWhiteSpace(report.PdfObjectKey))
        {
            var generated = await _bus.SendAsync(
                new GenerateSiteReportPdfCommand(request.ReportId, request.WorkspaceId),
                cancellationToken);
            if (generated.IsFailure)
            {
                return Result<byte[]>.Failure(generated.Error);
            }

            report = await LoadVisibleAsync(request, cancellationToken);
            if (report is null || string.IsNullOrWhiteSpace(report.PdfObjectKey))
            {
                return Result<byte[]>.Failure(StorageErrors.ObjectNotFound);
            }
        }

        var opened = await _pdfStore.OpenReadAsync(report.PdfObjectKey, cancellationToken);
        if (opened.IsFailure)
        {
            return Result<byte[]>.Failure(opened.Error);
        }

        await using var stream = opened.Value;
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        return Result<byte[]>.Success(buffer.ToArray());
    }

    private async Task<SiteReport?> LoadVisibleAsync(GetSiteReportPdfQuery request, CancellationToken cancellationToken)
    {
        var report = await _reports.GetByIdAsync(request.ReportId, cancellationToken);
        if (report is null
            || report.WorkspaceId != request.WorkspaceId
            || report.Status == SiteReportStatus.Discarded)
        {
            return null;
        }

        return report;
    }
}
