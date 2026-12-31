namespace SocialPublishing.Application.Ideation;

/// <summary>
/// Decisão sobre o pacote de ideias.
/// </summary>
public enum IdeaPackDecision
{
    /// <summary>
    /// Aprova o pacote.
    /// </summary>
    Approve = 1,

    /// <summary>
    /// Recusa o pacote.
    /// </summary>
    Reject = 2,

    /// <summary>
    /// Pede ajuste e devolve o pacote à agência.
    /// </summary>
    RequestChanges = 3,
}
