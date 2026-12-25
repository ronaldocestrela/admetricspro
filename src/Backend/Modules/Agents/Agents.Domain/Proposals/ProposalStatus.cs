namespace Agents.Domain.Proposals;

/// <summary>
/// Status do ciclo de vida de uma proposta de agente.
/// </summary>
public enum ProposalStatus
{
    /// <summary>
    /// Aguardando decisão humana.
    /// </summary>
    PendingApproval = 1,

    /// <summary>
    /// Aprovada.
    /// </summary>
    Approved = 2,

    /// <summary>
    /// Recusada.
    /// </summary>
    Rejected = 3,

    /// <summary>
    /// Substituída por uma versão mais nova.
    /// </summary>
    Superseded = 4,
}
