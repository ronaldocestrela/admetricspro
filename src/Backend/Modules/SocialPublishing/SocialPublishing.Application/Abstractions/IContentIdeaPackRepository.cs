using SocialPublishing.Domain.Ideation;

namespace SocialPublishing.Application.Abstractions;

/// <summary>
/// Repositório de persistência do agregado <see cref="ContentIdeaPack"/>.
/// </summary>
public interface IContentIdeaPackRepository
{
    /// <summary>
    /// Obtém um pacote pelo identificador, incluindo as ideias.
    /// </summary>
    /// <param name="id">Identificador do pacote.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O pacote ou <c>null</c>.</returns>
    Task<ContentIdeaPack?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém o pacote que contém a ideia informada.
    /// </summary>
    /// <param name="ideaId">Identificador da ideia.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O pacote ou <c>null</c>.</returns>
    Task<ContentIdeaPack?> GetByIdeaIdAsync(Guid ideaId, CancellationToken cancellationToken = default) =>
        Task.FromResult<ContentIdeaPack?>(null);

    /// <summary>
    /// Obtém o pacote originado pela corrida informada.
    /// </summary>
    /// <param name="runId">Identificador da corrida.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O pacote ou <c>null</c>.</returns>
    Task<ContentIdeaPack?> GetByRunIdAsync(Guid runId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista pacotes aprovados do workspace que cruzam o intervalo.
    /// </summary>
    /// <param name="workspaceId">Workspace dono.</param>
    /// <param name="rangeStart">Início inclusivo.</param>
    /// <param name="rangeEnd">Fim inclusivo.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Pacotes aprovados no intervalo.</returns>
    Task<IReadOnlyList<ContentIdeaPack>> ListApprovedByWorkspaceAndRangeAsync(
        Guid workspaceId,
        DateOnly rangeStart,
        DateOnly rangeEnd,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Adiciona um pacote ao contexto.
    /// </summary>
    /// <param name="pack">Agregado a persistir.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Tarefa de conclusão.</returns>
    Task AddAsync(ContentIdeaPack pack, CancellationToken cancellationToken = default);

    /// <summary>
    /// Remove um pacote órfão após falha posterior da corrida.
    /// </summary>
    /// <param name="pack">Agregado a remover.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Tarefa de conclusão.</returns>
    Task DeleteAsync(ContentIdeaPack pack, CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém um pacote rastreado para mutação, incluindo as ideias.
    /// </summary>
    /// <param name="id">Identificador do pacote.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O pacote ou <c>null</c>.</returns>
    Task<ContentIdeaPack?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Marca um pacote existente como modificado.
    /// </summary>
    /// <param name="pack">Agregado atualizado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Tarefa de conclusão.</returns>
    Task UpdateAsync(ContentIdeaPack pack, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista pacotes do workspace no status informado.
    /// </summary>
    /// <param name="workspaceId">Workspace dono.</param>
    /// <param name="status">Status filtrado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Pacotes no status solicitado.</returns>
    Task<IReadOnlyList<ContentIdeaPack>> ListByWorkspaceAndStatusAsync(
        Guid workspaceId,
        ContentIdeaPackStatus status,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista pacotes do workspace cujo intervalo cruza a janela civil, em qualquer status.
    /// </summary>
    /// <param name="workspaceId">Workspace dono.</param>
    /// <param name="rangeStart">Início inclusivo.</param>
    /// <param name="rangeEnd">Fim inclusivo.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Pacotes que cruzam o intervalo.</returns>
    Task<IReadOnlyList<ContentIdeaPack>> ListByWorkspaceAndRangeAsync(
        Guid workspaceId,
        DateOnly rangeStart,
        DateOnly rangeEnd,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ContentIdeaPack>>([]);
}
