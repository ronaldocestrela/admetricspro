using Agents.Domain.Paid;

namespace Agents.Application.Abstractions;

/// <summary>
/// Repositório da política de autonomia paga no banco do tenant.
/// </summary>
public interface IPaidAutonomyPolicyRepository
{
    /// <summary>
    /// Obtém a política do workspace, ou nulo se ainda não houver linha.
    /// </summary>
    /// <param name="workspaceId">Workspace dono.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>A política ou nulo.</returns>
    Task<PaidAutonomyPolicy?> GetByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adiciona a política ao contexto.
    /// </summary>
    /// <param name="policy">Agregado a persistir.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Tarefa de conclusão.</returns>
    Task AddAsync(PaidAutonomyPolicy policy, CancellationToken cancellationToken = default);

    /// <summary>
    /// Marca a política existente como modificada.
    /// </summary>
    /// <param name="policy">Agregado atualizado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Tarefa de conclusão.</returns>
    Task UpdateAsync(PaidAutonomyPolicy policy, CancellationToken cancellationToken = default);
}
