using Agents.Application.Abstractions;
using Agents.Application.Handoffs.DTOs;
using Agents.Domain;
using Agents.Domain.Handoffs;
using Agents.Domain.Runs;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Handoffs.Queries.GetAgentHandoffs;

/// <summary>
/// Manipulador da consulta <see cref="GetAgentHandoffsQuery"/>.
/// </summary>
public sealed class GetAgentHandoffsQueryHandler : IQueryHandler<GetAgentHandoffsQuery, AgentHandoffsDto>
{
    private static readonly AgentKind[] Destinations =
    [
        AgentKind.SocialIdeation,
        AgentKind.PaidMeta,
        AgentKind.PaidGoogle,
        AgentKind.PaidTikTok,
        AgentKind.PaidBing,
    ];

    private readonly IAgentHandoffRepository _handoffs;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="GetAgentHandoffsQueryHandler"/>.
    /// </summary>
    /// <param name="handoffs">Repositório dos handoffs no banco do tenant.</param>
    public GetAgentHandoffsQueryHandler(IAgentHandoffRepository handoffs)
    {
        _handoffs = handoffs ?? throw new ArgumentNullException(nameof(handoffs));
    }

    /// <inheritdoc />
    public async Task<Result<AgentHandoffsDto>> Handle(
        GetAgentHandoffsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.WorkspaceId == Guid.Empty)
        {
            return Result<AgentHandoffsDto>.Failure(AgentsErrors.WorkspaceRequired);
        }

        var listed = await _handoffs.ListByWorkspaceAsync(request.WorkspaceId, cancellationToken);
        var eligible = new List<AgentHandoffDestinationDto>();
        var blocked = new List<AgentHandoffDestinationDto>();
        var stale = new List<AgentHandoffDestinationDto>();

        foreach (var destination in Destinations)
        {
            var ofDestination = listed.Where(handoff => handoff.DestinationKind == destination).ToList();
            var current = ofDestination.FirstOrDefault(handoff => handoff.Status == HandoffStatus.Current);
            if (current is not null)
            {
                eligible.Add(AgentHandoffDestinationDto.From(current, AgentHandoffUiState.Eligible));
                continue;
            }

            var latestStale = ofDestination
                .Where(handoff => handoff.Status == HandoffStatus.Stale)
                .OrderByDescending(handoff => handoff.CreatedAtUtc)
                .ThenByDescending(handoff => handoff.Id)
                .FirstOrDefault();
            if (latestStale is not null)
            {
                stale.Add(AgentHandoffDestinationDto.From(latestStale, AgentHandoffUiState.Stale));
                continue;
            }

            blocked.Add(AgentHandoffDestinationDto.Blocked(destination));
        }

        return Result<AgentHandoffsDto>.Success(new AgentHandoffsDto(
            request.WorkspaceId,
            eligible,
            blocked,
            stale));
    }
}
