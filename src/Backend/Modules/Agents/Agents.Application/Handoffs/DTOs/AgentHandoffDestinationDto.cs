using System.Text.Json.Serialization;
using Agents.Domain.Handoffs;
using Agents.Domain.Runs;

namespace Agents.Application.Handoffs.DTOs;

/// <summary>
/// Destino de handoff classificado para a UI. Não inclui prompt nem JSON da proposta.
/// </summary>
/// <param name="DestinationKind">Kind autorizado ou bloqueado.</param>
/// <param name="State">Classificação da UI: elegível, bloqueado ou stale.</param>
/// <param name="HandoffId">Identificador do handoff usado na classificação, ou nulo quando bloqueado.</param>
/// <param name="SourceProposalId">Proposta de origem, ou nulo quando bloqueado.</param>
/// <param name="SourceKind">Kind da origem, ou nulo quando bloqueado.</param>
/// <param name="Status">Status persistido do handoff, ou nulo quando bloqueado.</param>
/// <param name="CreatedAtUtc">Instante UTC de abertura do handoff, ou nulo quando bloqueado.</param>
public sealed record AgentHandoffDestinationDto(
    [property: JsonConverter(typeof(JsonStringEnumConverter<AgentKind>))]
    AgentKind DestinationKind,
    [property: JsonConverter(typeof(JsonStringEnumConverter<AgentHandoffUiState>))]
    AgentHandoffUiState State,
    Guid? HandoffId,
    Guid? SourceProposalId,
    [property: JsonConverter(typeof(JsonStringEnumConverter<AgentKind>))]
    AgentKind? SourceKind,
    [property: JsonConverter(typeof(JsonStringEnumConverter<HandoffStatus>))]
    HandoffStatus? Status,
    DateTime? CreatedAtUtc)
{
    /// <summary>
    /// Projeta um destino bloqueado, sem linha de handoff.
    /// </summary>
    /// <param name="destinationKind">Kind sem handoff vigente nem obsoleto.</param>
    /// <returns>DTO com referências nulas.</returns>
    public static AgentHandoffDestinationDto Blocked(AgentKind destinationKind) =>
        new(destinationKind, AgentHandoffUiState.Blocked, null, null, null, null, null);

    /// <summary>
    /// Projeta um handoff persistido para a classificação da UI.
    /// </summary>
    /// <param name="handoff">Handoff vigente ou obsoleto.</param>
    /// <param name="state">Classificação correspondente ao status.</param>
    /// <returns>DTO com as referências do handoff.</returns>
    public static AgentHandoffDestinationDto From(AgentHandoff handoff, AgentHandoffUiState state)
    {
        ArgumentNullException.ThrowIfNull(handoff);

        return new AgentHandoffDestinationDto(
            handoff.DestinationKind,
            state,
            handoff.Id,
            handoff.SourceProposalId,
            handoff.SourceKind,
            handoff.Status,
            DateTime.SpecifyKind(handoff.CreatedAtUtc, DateTimeKind.Utc));
    }
}
