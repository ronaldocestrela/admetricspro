using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Abstractions;

/// <summary>
/// Repositório dos metadados de snapshot de crawl no banco do tenant.
/// </summary>
public interface ISiteCrawlSnapshotRepository
{
    /// <summary>
    /// Adiciona os metadados ao contexto.
    /// </summary>
    /// <param name="record">Metadados já validados.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Tarefa de conclusão.</returns>
    Task AddAsync(SiteCrawlSnapshotRecord record, CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém o snapshot mais recente do workspace.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Os metadados ou <c>null</c> se o workspace ainda não tiver snapshot.</returns>
    Task<SiteCrawlSnapshotRecord?> GetLatestByWorkspaceAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default);
}
