using Agents.Domain.Proposals;

namespace Agents.Application.Abstractions;

/// <summary>
/// Repositório de persistência do agregado <see cref="AgentProposal"/> no banco do tenant.
/// </summary>
public interface IAgentProposalRepository
{
    /// <summary>
    /// Obtém uma proposta pelo identificador, incluindo a decisão humana quando existir.
    /// </summary>
    /// <param name="id">Identificador da proposta.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>A proposta ou <c>null</c> se não existir.</returns>
    Task<AgentProposal?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém a proposta de maior versão originada pela execução informada.
    /// </summary>
    /// <param name="runId">Identificador da execução de origem.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>A proposta de maior versão da corrida, ou <c>null</c> se não existir.</returns>
    Task<AgentProposal?> GetByRunIdAsync(Guid runId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adiciona uma proposta ao contexto.
    /// </summary>
    /// <param name="proposal">Agregado a persistir.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Tarefa de conclusão.</returns>
    Task AddAsync(AgentProposal proposal, CancellationToken cancellationToken = default);

    /// <summary>
    /// Marca uma proposta existente como modificada no contexto, inclusive a decisão associada.
    /// </summary>
    /// <param name="proposal">Agregado atualizado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Tarefa de conclusão.</returns>
    Task UpdateAsync(AgentProposal proposal, CancellationToken cancellationToken = default);

    /// <summary>
    /// Conta as propostas de um workspace em um status.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace.</param>
    /// <param name="status">Status a filtrar.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Quantidade de propostas do workspace nesse status.</returns>
    Task<int> CountByWorkspaceAndStatusAsync(
        Guid workspaceId,
        ProposalStatus status,
        CancellationToken cancellationToken = default);
}
