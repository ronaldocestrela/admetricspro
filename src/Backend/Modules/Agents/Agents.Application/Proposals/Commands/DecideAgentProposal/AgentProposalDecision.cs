namespace Agents.Application.Proposals.Commands.DecideAgentProposal;

/// <summary>
/// Decisão humana pedida sobre uma proposta pendente.
/// </summary>
public enum AgentProposalDecision
{
    /// <summary>
    /// Aprova a proposta. O comentário é opcional.
    /// </summary>
    Approve = 1,

    /// <summary>
    /// Recusa a proposta. O comentário é obrigatório.
    /// </summary>
    Reject = 2,
}
