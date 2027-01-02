namespace Agents.Domain.Paid;

/// <summary>
/// Ação de mídia paga avaliada pela política de autonomia.
/// </summary>
public enum PaidAutonomyAction
{
    /// <summary>
    /// Pausar campanha ou conjunto.
    /// </summary>
    Pause = 1,

    /// <summary>
    /// Reduzir orçamento diário até o piso.
    /// </summary>
    DecreaseBudget = 2,

    /// <summary>
    /// Aumentar orçamento diário.
    /// </summary>
    IncreaseBudget = 3,

    /// <summary>
    /// Aumentar lance.
    /// </summary>
    IncreaseBid = 4,

    /// <summary>
    /// Ampliar idade, praça ou interesse.
    /// </summary>
    ExpandAudience = 5,

    /// <summary>
    /// Criar campanha.
    /// </summary>
    CreateCampaign = 6,
}
