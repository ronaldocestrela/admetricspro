namespace Agents.Domain.Paid;

/// <summary>
/// Modo de autonomia da mídia paga no workspace.
/// </summary>
public enum PaidAutonomyMode
{
    /// <summary>
    /// Só recomenda. Qualquer escrita na rede é recusada.
    /// </summary>
    RecommendOnly = 1,

    /// <summary>
    /// Autoriza pausar e reduzir orçamento até o piso. Aumentos e criação ficam de fora.
    /// </summary>
    PauseAndBudgetDown = 2,
}
