using SocialPublishing.Domain.Planning;

namespace SocialPublishing.Application.Planning.Agent;

/// <summary>
/// Resultado bruto do agente de planejamento antes do gate de domínio.
/// </summary>
/// <param name="Proposal">Proposta de cronograma.</param>
/// <param name="Rationale">Justificativa estratégica em linguagem natural.</param>
public sealed record EditorialPlanningAgentResult(
    EditorialPlanProposal Proposal,
    string Rationale);