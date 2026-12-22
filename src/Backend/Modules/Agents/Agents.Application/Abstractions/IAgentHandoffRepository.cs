using Agents.Domain.Handoffs;
using Agents.Domain.Runs;

namespace Agents.Application.Abstractions;

/// <summary>
/// Repositório de persistência do agregado <see cref="AgentHandoff"/> no banco do tenant.
/// </summary>
public interface IAgentHandoffRepository
{
    /// <summary>
    /// Obtém um handoff pelo identificador.
    /// </summary>
    /// <param name="id">Identificador do handoff.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O handoff ou <c>null</c> se não existir.</returns>
    Task<AgentHandoff?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém o handoff vigente do workspace para o kind destino.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace.</param>
    /// <param name="destinationKind">Kind autorizado pelo handoff.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O handoff <see cref="HandoffStatus.Current"/> ou <c>null</c> se não houver.</returns>
    Task<AgentHandoff?> GetCurrentByWorkspaceAndDestinationAsync(
        Guid workspaceId,
        AgentKind destinationKind,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista os handoffs vigentes de um workspace.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Os handoffs <see cref="HandoffStatus.Current"/> do workspace.</returns>
    Task<IReadOnlyList<AgentHandoff>> ListCurrentByWorkspaceAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista todos os handoffs de um workspace, vigentes e obsoletos.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Os handoffs <see cref="HandoffStatus.Current"/> e <see cref="HandoffStatus.Stale"/> do workspace.</returns>
    Task<IReadOnlyList<AgentHandoff>> ListByWorkspaceAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Adiciona um handoff ao contexto.
    /// </summary>
    /// <param name="handoff">Agregado a persistir.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Tarefa de conclusão.</returns>
    Task AddAsync(AgentHandoff handoff, CancellationToken cancellationToken = default);

    /// <summary>
    /// Marca um handoff existente como modificado no contexto.
    /// </summary>
    /// <param name="handoff">Agregado atualizado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Tarefa de conclusão.</returns>
    Task UpdateAsync(AgentHandoff handoff, CancellationToken cancellationToken = default);
}
