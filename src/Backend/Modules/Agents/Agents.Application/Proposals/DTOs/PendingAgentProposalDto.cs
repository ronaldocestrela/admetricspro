using System.Text.Json.Serialization;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;

namespace Agents.Application.Proposals.DTOs;

/// <summary>
/// Proposta pendente de aprovação. Inclui o JSON aceito pelo gate e omite prompt, resposta crua e decisão.
/// </summary>
/// <param name="ProposalId">Identificador da proposta pendente.</param>
/// <param name="WorkspaceId">Workspace dono da proposta.</param>
/// <param name="AgentKind">Tipo de agente da proposta.</param>
/// <param name="RunId">Execução de origem.</param>
/// <param name="Version">Versão da proposta pendente.</param>
/// <param name="Status">Status atual. A lista devolve <see cref="ProposalStatus.PendingApproval"/>.</param>
/// <param name="PayloadJson">JSON opaco aceito pelo gate.</param>
public sealed record PendingAgentProposalDto(
    Guid ProposalId,
    Guid WorkspaceId,
    [property: JsonConverter(typeof(JsonStringEnumConverter<AgentKind>))]
    AgentKind AgentKind,
    Guid RunId,
    int Version,
    [property: JsonConverter(typeof(JsonStringEnumConverter<ProposalStatus>))]
    ProposalStatus Status,
    string PayloadJson)
{
    /// <summary>
    /// Projeta a proposta pendente para o contrato da consulta.
    /// </summary>
    /// <param name="proposal">Proposta <see cref="ProposalStatus.PendingApproval"/>.</param>
    /// <returns>DTO com o documento da pendente.</returns>
    public static PendingAgentProposalDto From(AgentProposal proposal)
    {
        ArgumentNullException.ThrowIfNull(proposal);

        return new PendingAgentProposalDto(
            proposal.Id,
            proposal.WorkspaceId,
            proposal.Kind,
            proposal.RunId,
            proposal.Version,
            proposal.Status,
            proposal.PayloadJson);
    }
}
