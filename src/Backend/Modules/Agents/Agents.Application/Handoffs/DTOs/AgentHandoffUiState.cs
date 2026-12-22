namespace Agents.Application.Handoffs.DTOs;

/// <summary>
/// Classificação de um destino de handoff para a UI. Não é persistida no agregado.
/// </summary>
public enum AgentHandoffUiState
{
    /// <summary>
    /// Há handoff vigente. O comando do agente destino pode enfileirar.
    /// </summary>
    Eligible = 1,

    /// <summary>
    /// Não há linha de handoff para o destino. A estratégia ainda não autorizou ou o canal não gerou o kind pago.
    /// </summary>
    Blocked = 2,

    /// <summary>
    /// Só restam handoffs obsoletos. A estratégia de origem deixou de ser a vigente.
    /// </summary>
    Stale = 3,
}
