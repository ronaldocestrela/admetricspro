using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Storage;
using BuildingBlocks.Domain.Primitives;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Reports.Commands.GenerateSiteReportPdf;

/// <summary>
/// Renderiza o PDF, faz put no bucket de relatórios e só então grava a chave.
/// </summary>
public sealed class GenerateSiteReportPdfCommandHandler : ICommandHandler<GenerateSiteReportPdfCommand>
{
    private readonly ISiteReportRepository _reports;
    private readonly ISiteIntelligenceUnitOfWork _unitOfWork;
    private readonly ISiteReportPdfGenerator _generator;
    private readonly IReportPdfStore _pdfStore;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="GenerateSiteReportPdfCommandHandler"/>.
    /// </summary>
    /// <param name="reports">Repositório dos relatórios.</param>
    /// <param name="unitOfWork">Commit do schema siteintel.</param>
    /// <param name="generator">Gerador HTML para PDF.</param>
    /// <param name="pdfStore">Porta do bucket de relatórios.</param>
    public GenerateSiteReportPdfCommandHandler(
        ISiteReportRepository reports,
        ISiteIntelligenceUnitOfWork unitOfWork,
        ISiteReportPdfGenerator generator,
        IReportPdfStore pdfStore)
    {
        _reports = reports ?? throw new ArgumentNullException(nameof(reports));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _generator = generator ?? throw new ArgumentNullException(nameof(generator));
        _pdfStore = pdfStore ?? throw new ArgumentNullException(nameof(pdfStore));
    }

    /// <inheritdoc />
    public async Task<Result> Handle(GenerateSiteReportPdfCommand request, CancellationToken cancellationToken)
    {
        if (request.WorkspaceId == Guid.Empty)
        {
            return Result.Failure(SiteIntelligenceErrors.WorkspaceRequired);
        }

        if (request.ReportId == Guid.Empty)
        {
            return Result.Failure(SiteIntelligenceErrors.ReportNotFound);
        }

        var report = await _reports.GetByIdForUpdateAsync(request.ReportId, cancellationToken);
        if (report is null
            || report.WorkspaceId != request.WorkspaceId
            || report.Status == SiteReportStatus.Discarded)
        {
            return Result.Failure(SiteIntelligenceErrors.ReportNotFound);
        }

        if (!string.IsNullOrWhiteSpace(report.PdfObjectKey))
        {
            return Result.Success();
        }

        var generated = await _generator.GenerateAsync(SiteReportPdfModel.From(report), cancellationToken);
        if (generated.IsFailure)
        {
            return Result.Failure(generated.Error);
        }

        await using var stream = new MemoryStream(generated.Value);
        var saved = await _pdfStore.SaveAsync(report.WorkspaceId, report.Id, stream, cancellationToken);
        if (saved.IsFailure)
        {
            return Result.Failure(saved.Error);
        }

        var assigned = report.AssignPdfObjectKey(saved.Value);
        if (assigned.IsFailure)
        {
            await _pdfStore.DeleteAsync(saved.Value, cancellationToken);
            return assigned;
        }

        await _reports.UpdateAsync(report, cancellationToken);
        try
        {
            await _unitOfWork.CommitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            await _pdfStore.DeleteAsync(saved.Value, CancellationToken.None);
            throw;
        }
        catch (Exception)
        {
            await _pdfStore.DeleteAsync(saved.Value, cancellationToken);
            return Result.Failure(StorageErrors.WriteFailed);
        }

        return Result.Success();
    }
}
