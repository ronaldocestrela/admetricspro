using Agents.Domain.Runs;

namespace Agents.Application.Abstractions;

/// <summary>
/// Repositório de persistência do agregado <see cref="AgentRun"/> no banco do tenant.
/// </summary>
public interface IAgentRunRepository
{
    /// <summary>
    /// Obtém uma execução pelo identificador.
    /// </summary>
    /// <param name="id">Identificador da execução.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>A execução ou <c>null</c> se não existir.</returns>
    Task<AgentRun?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém a execução de maior tentativa para a chave idempotente no workspace e no kind.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace.</param>
    /// <param name="kind">Tipo de agente.</param>
    /// <param name="idempotencyKey">Chave já composta.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>A execução mais recente da chave, ou <c>null</c> se não houver.</returns>
    Task<AgentRun?> GetLatestByIdempotencyKeyAsync(
        Guid workspaceId,
        AgentKind kind,
        string idempotencyKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Adiciona uma execução ao contexto.
    /// </summary>
    /// <param name="run">Agregado a persistir.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Tarefa de conclusão.</returns>
    Task AddAsync(AgentRun run, CancellationToken cancellationToken = default);

    /// <summary>
    /// Marca uma execução existente como modificada no contexto.
    /// </summary>
    /// <param name="run">Agregado atualizado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Tarefa de conclusão.</returns>
    Task UpdateAsync(AgentRun run, CancellationToken cancellationToken = default);

    /// <summary>
    /// Conta as execuções persistidas de um workspace.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Quantidade de execuções do workspace.</returns>
    Task<int> CountByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista as execuções persistidas de um workspace.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>As execuções do workspace, sem ordem garantida.</returns>
    Task<IReadOnlyList<AgentRun>> ListByWorkspaceAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default);
}
