using Agents.Domain.Dossiers;

namespace Agents.Application.Abstractions;

/// <summary>
/// Repositório de persistência do agregado <see cref="ClientDossier"/> no banco do tenant.
/// </summary>
public interface IClientDossierRepository
{
    /// <summary>
    /// Obtém a revisão vigente do workspace, a de maior versão em <see cref="DossierStatus.Current"/>.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>A revisão vigente ou <c>null</c> se não houver.</returns>
    Task<ClientDossier?> GetCurrentByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista as revisões vigentes de todos os workspaces do tenant.
    /// </summary>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Uma revisão <see cref="DossierStatus.Current"/> por workspace que tenha dossiê vigente.</returns>
    Task<IReadOnlyList<ClientDossier>> ListCurrentAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Adiciona uma revisão ao contexto.
    /// </summary>
    /// <param name="dossier">Agregado a persistir.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Tarefa de conclusão.</returns>
    Task AddAsync(ClientDossier dossier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Marca uma revisão existente como modificada no contexto.
    /// </summary>
    /// <param name="dossier">Agregado atualizado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Tarefa de conclusão.</returns>
    Task UpdateAsync(ClientDossier dossier, CancellationToken cancellationToken = default);
}
