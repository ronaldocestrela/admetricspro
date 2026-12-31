namespace SocialPublishing.Domain.Ideation;

/// <summary>
/// Status do pacote de ideias. A ideia não possui status próprio: o pacote é a unidade de decisão.
/// </summary>
public enum ContentIdeaPackStatus
{
    /// <summary>
    /// Pacote gerado, ainda na revisão da agência.
    /// </summary>
    Proposed = 1,

    /// <summary>
    /// Pacote enviado ao cliente e aguardando decisão.
    /// </summary>
    PendingApproval = 2,

    /// <summary>
    /// Pacote aprovado. A materialização em rascunhos ocorre na fase seguinte.
    /// </summary>
    Approved = 3,

    /// <summary>
    /// Pacote recusado.
    /// </summary>
    Rejected = 4,

    /// <summary>
    /// Cliente pediu ajuste. A agência revisa e reenvia.
    /// </summary>
    ChangesRequested = 5,
}
