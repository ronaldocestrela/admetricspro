using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using SiteIntelligence.Application.Abstractions;

namespace SiteIntelligence.Application.Reports.Commands.RecordSiteReport;

/// <summary>
/// Persiste o relatório da corrida e devolve o identificador para a proposta.
/// </summary>
public sealed class RecordSiteReportCommandHandler : ICommandHandler<RecordSiteReportCommand, Guid>
{
    private readonly ISiteReportStore _store;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="RecordSiteReportCommandHandler"/>.
    /// </summary>
    /// <param name="store">Store dos relatórios no schema siteintel.</param>
    public RecordSiteReportCommandHandler(ISiteReportStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    /// <inheritdoc />
    public Task<Result<Guid>> Handle(RecordSiteReportCommand request, CancellationToken cancellationToken) =>
        _store.RecordAsync(request.WorkspaceId, request.Kind, request.RunId, cancellationToken);
}
