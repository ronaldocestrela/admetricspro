using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Storage;
using BuildingBlocks.Domain.Primitives;
using SiteIntelligence.Application.Abstractions;

namespace SiteIntelligence.Application.Reports.Commands.DiscardSiteReport;

/// <summary>
/// Marca o relatório da corrida como descartado e apaga o PDF quando existir.
/// </summary>
public sealed class DiscardSiteReportCommandHandler : ICommandHandler<DiscardSiteReportCommand>
{
    private readonly ISiteReportStore _store;
    private readonly ISiteReportRepository _reports;
    private readonly IReportPdfStore _pdfStore;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="DiscardSiteReportCommandHandler"/>.
    /// </summary>
    /// <param name="store">Store dos relatórios no schema siteintel.</param>
    /// <param name="reports">Repositório para ler a chave do PDF antes do descarte.</param>
    /// <param name="pdfStore">Porta do bucket de relatórios.</param>
    public DiscardSiteReportCommandHandler(
        ISiteReportStore store,
        ISiteReportRepository reports,
        IReportPdfStore pdfStore)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _reports = reports ?? throw new ArgumentNullException(nameof(reports));
        _pdfStore = pdfStore ?? throw new ArgumentNullException(nameof(pdfStore));
    }

    /// <inheritdoc />
    public async Task<Result> Handle(DiscardSiteReportCommand request, CancellationToken cancellationToken)
    {
        var report = await _reports.GetByRunIdAsync(request.RunId, cancellationToken);
        var pdfKey = report?.PdfObjectKey;

        var discarded = await _store.DiscardAsync(request.RunId, cancellationToken);
        if (discarded.IsFailure)
        {
            return discarded;
        }

        if (!string.IsNullOrWhiteSpace(pdfKey))
        {
            var deleted = await _pdfStore.DeleteAsync(pdfKey, cancellationToken);
            if (deleted.IsFailure)
            {
                return deleted;
            }
        }

        return Result.Success();
    }
}
