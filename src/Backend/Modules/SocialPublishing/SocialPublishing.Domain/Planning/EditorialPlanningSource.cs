namespace SocialPublishing.Domain.Planning;

/// <summary>
/// Origem da grade de slots usada na materialização do plano editorial.
/// </summary>
public enum EditorialPlanningSource
{
    /// <summary>
    /// Cronograma gerado pelo <see cref="EditorialCalendarPlanner"/> determinístico.
    /// </summary>
    Deterministic = 0,

    /// <summary>
    /// Cronograma proposto pelo agente de IA e aceito pelo <see cref="EditorialPlanProposalGate"/>.
    /// </summary>
    Agent = 1,
}