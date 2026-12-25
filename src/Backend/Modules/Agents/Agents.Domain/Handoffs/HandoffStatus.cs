namespace Agents.Domain.Handoffs;

/// <summary>
/// Situação de um handoff que autoriza o próximo agente.
/// </summary>
public enum HandoffStatus
{
    /// <summary>
    /// Handoff vigente. O comando do agente destino pode enfileirar.
    /// </summary>
    Current = 1,

    /// <summary>
    /// Handoff invalidado porque a estratégia de origem deixou de ser a vigente.
    /// </summary>
    Stale = 2,
}
