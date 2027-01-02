namespace Agents.Domain.Paid;

/// <summary>
/// Situação de um item do plano. Os estados de envio à rede entram na fase 2.
/// </summary>
public enum PaidPlanItemStatus
{
    /// <summary>
    /// Rascunho ainda incompleto.
    /// </summary>
    Draft = 1,

    /// <summary>
    /// Item elegível para subir depois da verba aprovada.
    /// </summary>
    ReadyToLaunch = 2,

    /// <summary>
    /// Item só de recomendação. Permanece no plano e não entra na verba.
    /// </summary>
    RecommendationOnly = 3,
}
