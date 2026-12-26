using BuildingBlocks.Domain.Primitives;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Abstractions;

/// <summary>
/// Porta de aplicação que grava, relê e descarta o relatório produzido por uma corrida.
/// </summary>
public interface ISiteReportStore
{
    /// <summary>
    /// Grava o relatório da corrida ou devolve o identificador já persistido para o mesmo <paramref name="runId"/>.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace.</param>
    /// <param name="kind">Tipo do relatório.</param>
    /// <param name="runId">Identificador da corrida.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O identificador do relatório ou falha de contrato.</returns>
    Task<Result<Guid>> RecordAsync(
        Guid workspaceId,
        SiteReportKind kind,
        Guid runId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém o relatório da corrida.
    /// </summary>
    /// <param name="runId">Identificador da corrida.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O relatório ou <c>null</c> se não existir.</returns>
    Task<SiteReport?> GetByRunIdAsync(Guid runId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Descarta o relatório da corrida quando a proposta não foi materializada.
    /// </summary>
    /// <param name="runId">Identificador da corrida.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Sucesso, <c>Site.ReportNotFound</c> ou falha de transição.</returns>
    Task<Result> DiscardAsync(Guid runId, CancellationToken cancellationToken = default);
}
