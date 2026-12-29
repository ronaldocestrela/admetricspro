using BuildingBlocks.Domain.Primitives;
using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Abstractions;

/// <summary>
/// Porta que grava e relê o snapshot de crawl: metadados no SQL e JSON no object storage.
/// </summary>
public interface ISiteCrawlSnapshotStore
{
    /// <summary>
    /// Faz put do JSON e só então grava os metadados.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace.</param>
    /// <param name="runId">Corrida que originou o crawl.</param>
    /// <param name="sourceKind">Kind da corrida de origem.</param>
    /// <param name="snapshot">Snapshot em memória.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Sucesso ou falha de storage ou de contrato.</returns>
    Task<Result> SaveAsync(
        Guid workspaceId,
        Guid runId,
        SiteReportKind sourceKind,
        SiteCrawlSnapshot snapshot,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Relê o JSON pela chave persistida.
    /// </summary>
    /// <param name="objectKey">Chave no bucket de relatórios.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O snapshot ou falha estável de storage.</returns>
    Task<Result<SiteCrawlSnapshot>> LoadAsync(
        string objectKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Tenta reutilizar o último snapshot do workspace se tiver menos de 24 horas e a mesma semente.
    /// Objeto ausente, JSON inválido, semente diferente ou snapshot expirado devolvem nulo, sem falhar.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace.</param>
    /// <param name="seedUrl">URL semente atual.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O snapshot reutilizável, nulo quando o crawl precisa rodar de novo, ou falha de contrato.</returns>
    Task<Result<SiteCrawlSnapshot?>> TryGetReusableAsync(
        Guid workspaceId,
        string seedUrl,
        CancellationToken cancellationToken = default);
}
