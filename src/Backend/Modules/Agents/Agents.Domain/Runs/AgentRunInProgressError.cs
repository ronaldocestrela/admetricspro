using BuildingBlocks.Domain.Primitives;

namespace Agents.Domain.Runs;

/// <summary>
/// Conflito quando já existe execução <see cref="AgentRunStatus.Queued"/> ou <see cref="AgentRunStatus.Running"/> para a mesma chave.
/// </summary>
public sealed record AgentRunInProgressError : Error
{
    /// <summary>
    /// Inicializa o conflito com o identificador da execução ativa.
    /// </summary>
    /// <param name="runId">Identificador da execução que já está na fila ou em andamento.</param>
    public AgentRunInProgressError(Guid runId)
        : base(
            "Agents.RunInProgress",
            "Já existe execução ativa para esta chave.",
            ErrorType.Conflict)
    {
        RunId = runId;
    }

    /// <summary>
    /// Obtém o identificador da execução ativa.
    /// </summary>
    public Guid RunId { get; }
}
