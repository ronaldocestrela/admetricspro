namespace Agents.Application.Handoffs.DTOs;

/// <summary>
/// Destinos de handoff de um workspace, separados em elegíveis, bloqueados e stale.
/// </summary>
/// <param name="WorkspaceId">Workspace consultado.</param>
/// <param name="Eligible">Destinos com handoff vigente, na ordem da plataforma.</param>
/// <param name="Blocked">Destinos sem linha de handoff, na ordem da plataforma.</param>
/// <param name="Stale">Destinos só com handoff obsoleto, na ordem da plataforma.</param>
public sealed record AgentHandoffsDto(
    Guid WorkspaceId,
    IReadOnlyList<AgentHandoffDestinationDto> Eligible,
    IReadOnlyList<AgentHandoffDestinationDto> Blocked,
    IReadOnlyList<AgentHandoffDestinationDto> Stale);
