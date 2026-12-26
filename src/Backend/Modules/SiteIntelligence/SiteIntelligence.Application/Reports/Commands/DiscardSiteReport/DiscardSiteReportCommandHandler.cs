using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using SiteIntelligence.Application.Abstractions;

namespace SiteIntelligence.Application.Reports.Commands.DiscardSiteReport;

/// <summary>
/// Marca o relatório da corrida como descartado.
/// </summary>
public sealed class DiscardSiteReportCommandHandler : ICommandHandler<DiscardSiteReportCommand>
{
    private readonly ISiteReportStore _store;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="DiscardSiteReportCommandHandler"/>.
    /// </summary>
    /// <param name="store">Store dos relatórios no schema siteintel.</param>
    public DiscardSiteReportCommandHandler(ISiteReportStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    /// <inheritdoc />
    public Task<Result> Handle(DiscardSiteReportCommand request, CancellationToken cancellationToken) =>
        _store.DiscardAsync(request.RunId, cancellationToken);
}
