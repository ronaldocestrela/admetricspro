using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Abstractions;

/// <summary>
/// Repositório de persistência do agregado <see cref="SiteReport"/> no banco do tenant.
/// </summary>
public interface ISiteReportRepository
{
    /// <summary>
    /// Obtém um relatório pelo identificador, incluindo os achados.
    /// </summary>
    /// <param name="id">Identificador do relatório.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O relatório ou <c>null</c> se não existir.</returns>
    Task<SiteReport?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém o relatório pelo identificador com tracking para gravar a chave do PDF.
    /// </summary>
    /// <param name="id">Identificador do relatório.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O relatório rastreado ou <c>null</c> se não existir.</returns>
    Task<SiteReport?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém o relatório da corrida, incluindo os achados.
    /// </summary>
    /// <param name="runId">Identificador da corrida.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O relatório ou <c>null</c> se não existir.</returns>
    Task<SiteReport?> GetByRunIdAsync(Guid runId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém o relatório da corrida com tracking para mutação de status.
    /// </summary>
    /// <param name="runId">Identificador da corrida.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O relatório rastreado ou <c>null</c> se não existir.</returns>
    Task<SiteReport?> GetByRunIdForUpdateAsync(Guid runId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adiciona um relatório ao contexto.
    /// </summary>
    /// <param name="report">Agregado a persistir.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Tarefa de conclusão.</returns>
    Task AddAsync(SiteReport report, CancellationToken cancellationToken = default);

    /// <summary>
    /// Marca um relatório existente como modificado no contexto.
    /// </summary>
    /// <param name="report">Agregado atualizado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Tarefa de conclusão.</returns>
    Task UpdateAsync(SiteReport report, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista os relatórios de um workspace e kind, incluindo os achados.
    /// Relatórios <see cref="SiteReportStatus.Discarded"/> ficam de fora.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace.</param>
    /// <param name="kind">Tipo do relatório.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Os relatórios do par informado, sem ordem garantida.</returns>
    Task<IReadOnlyList<SiteReport>> ListByWorkspaceAndKindAsync(
        Guid workspaceId,
        SiteReportKind kind,
        CancellationToken cancellationToken = default);
}
