namespace Agents.Domain.Runs;

/// <summary>
/// Status do ciclo de vida de uma execução de agente.
/// </summary>
public enum AgentRunStatus
{
    /// <summary>
    /// Enfileirada, ainda sem execução.
    /// </summary>
    Queued = 1,

    /// <summary>
    /// Em execução.
    /// </summary>
    Running = 2,

    /// <summary>
    /// Concluída com sucesso.
    /// </summary>
    Succeeded = 3,

    /// <summary>
    /// Concluída com falha.
    /// </summary>
    Failed = 4,
}
