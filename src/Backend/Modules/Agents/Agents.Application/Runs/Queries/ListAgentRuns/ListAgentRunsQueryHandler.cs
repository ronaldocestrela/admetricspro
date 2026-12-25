using Agents.Application.Abstractions;
using Agents.Application.Runs.DTOs;
using Agents.Domain;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Runs.Queries.ListAgentRuns;

/// <summary>
/// Manipulador da consulta <see cref="ListAgentRunsQuery"/>.
/// </summary>
public sealed class ListAgentRunsQueryHandler : IQueryHandler<ListAgentRunsQuery, IReadOnlyList<AgentRunDto>>
{
    private readonly IAgentRunRepository _runs;
    private readonly IAgentProposalRepository _proposals;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="ListAgentRunsQueryHandler"/>.
    /// </summary>
    /// <param name="runs">Repositório das execuções no banco do tenant.</param>
    /// <param name="proposals">Repositório das propostas, usado só para a referência de saída.</param>
    public ListAgentRunsQueryHandler(IAgentRunRepository runs, IAgentProposalRepository proposals)
    {
        _runs = runs ?? throw new ArgumentNullException(nameof(runs));
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<AgentRunDto>>> Handle(
        ListAgentRunsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.WorkspaceId == Guid.Empty)
        {
            return Result<IReadOnlyList<AgentRunDto>>.Failure(AgentsErrors.WorkspaceRequired);
        }

        var listed = await _runs.ListByWorkspaceAsync(request.WorkspaceId, cancellationToken);
        var ordered = listed
            .OrderByDescending(run => run.QueuedAtUtc)
            .ThenByDescending(run => run.Id)
            .ToList();

        var snapshots = new List<AgentRunDto>(ordered.Count);
        foreach (var run in ordered)
        {
            var proposal = await _proposals.GetByRunIdAsync(run.Id, cancellationToken);
            snapshots.Add(AgentRunDto.From(run, proposal?.Id));
        }

        return Result<IReadOnlyList<AgentRunDto>>.Success(snapshots);
    }
}
