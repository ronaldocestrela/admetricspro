using System.Text.Json.Serialization;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;

namespace Agents.Application.Proposals.DTOs;

/// <summary>
/// Proposta aprovada vigente de um workspace e kind. Inclui o JSON aceito pelo gate e omite prompt e resposta crua.
/// </summary>
/// <param name="ProposalId">Identificador da proposta vigente.</param>
/// <param name="WorkspaceId">Workspace dono da proposta.</param>
/// <param name="AgentKind">Tipo de agente da proposta.</param>
/// <param name="RunId">Execução de origem.</param>
/// <param name="Version">Versão da proposta vigente.</param>
/// <param name="Status">Status atual. A leitura da vigente devolve <see cref="ProposalStatus.Approved"/>.</param>
/// <param name="PayloadJson">JSON opaco aceito pelo gate.</param>
/// <param name="DecidedByUserId">Usuário que aprovou.</param>
/// <param name="DecidedAtUtc">Instante UTC da aprovação.</param>
/// <param name="Comment">Comentário aparado da aprovação, ou nulo.</param>
public sealed record CurrentApprovedProposalDto(
    Guid ProposalId,
    Guid WorkspaceId,
    [property: JsonConverter(typeof(JsonStringEnumConverter<AgentKind>))]
    AgentKind AgentKind,
    Guid RunId,
    int Version,
    [property: JsonConverter(typeof(JsonStringEnumConverter<ProposalStatus>))]
    ProposalStatus Status,
    string PayloadJson,
    Guid DecidedByUserId,
    DateTime DecidedAtUtc,
    string? Comment)
{
    /// <summary>
    /// Projeta a proposta aprovada vigente para o contrato da consulta.
    /// </summary>
    /// <param name="proposal">Proposta <see cref="ProposalStatus.Approved"/> com decisão gravada.</param>
    /// <returns>DTO com o documento da vigente.</returns>
    public static CurrentApprovedProposalDto From(AgentProposal proposal)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(proposal.Decision);

        return new CurrentApprovedProposalDto(
            proposal.Id,
            proposal.WorkspaceId,
            proposal.Kind,
            proposal.RunId,
            proposal.Version,
            proposal.Status,
            proposal.PayloadJson,
            proposal.Decision.DecidedByUserId,
            DateTime.SpecifyKind(proposal.Decision.DecidedAtUtc, DateTimeKind.Utc),
            proposal.Decision.Comment);
    }
}
