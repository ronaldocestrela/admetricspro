using System.Text.Json.Serialization;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;

namespace Agents.Application.Proposals.DTOs;

/// <summary>
/// Resultado da decisão humana sobre uma proposta. Não inclui o JSON da proposta.
/// </summary>
/// <param name="ProposalId">Identificador da proposta decidida.</param>
/// <param name="WorkspaceId">Workspace dono da proposta.</param>
/// <param name="AgentKind">Tipo de agente que originou a proposta.</param>
/// <param name="RunId">Execução de origem.</param>
/// <param name="Version">Versão da proposta decidida.</param>
/// <param name="Status">Status após a decisão.</param>
/// <param name="DecidedByUserId">Usuário autenticado que decidiu.</param>
/// <param name="DecidedAtUtc">Instante UTC da decisão.</param>
/// <param name="Comment">Comentário aparado, ou nulo na aprovação sem texto.</param>
public sealed record AgentProposalDecisionDto(
    Guid ProposalId,
    Guid WorkspaceId,
    [property: JsonConverter(typeof(JsonStringEnumConverter<AgentKind>))]
    AgentKind AgentKind,
    Guid RunId,
    int Version,
    [property: JsonConverter(typeof(JsonStringEnumConverter<ProposalStatus>))]
    ProposalStatus Status,
    Guid DecidedByUserId,
    DateTime DecidedAtUtc,
    string? Comment)
{
    /// <summary>
    /// Projeta o agregado já decidido para o contrato da API.
    /// </summary>
    /// <param name="proposal">Proposta com decisão gravada.</param>
    /// <returns>DTO sem payload JSON.</returns>
    public static AgentProposalDecisionDto From(AgentProposal proposal)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(proposal.Decision);

        return new AgentProposalDecisionDto(
            proposal.Id,
            proposal.WorkspaceId,
            proposal.Kind,
            proposal.RunId,
            proposal.Version,
            proposal.Status,
            proposal.Decision.DecidedByUserId,
            DateTime.SpecifyKind(proposal.Decision.DecidedAtUtc, DateTimeKind.Utc),
            proposal.Decision.Comment);
    }
}
