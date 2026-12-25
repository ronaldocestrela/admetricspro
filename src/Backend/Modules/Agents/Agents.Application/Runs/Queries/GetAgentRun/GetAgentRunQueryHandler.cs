using Agents.Application.Abstractions;
using Agents.Application.Runs.DTOs;
using Agents.Domain;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Runs.Queries.GetAgentRun;

/// <summary>
/// Manipulador da consulta <see cref="GetAgentRunQuery"/>.
/// </summary>
public sealed class GetAgentRunQueryHandler : IQueryHandler<GetAgentRunQuery, AgentRunDto>
{
    private readonly IAgentRunRepository _runs;
    private readonly IAgentProposalRepository _proposals;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="GetAgentRunQueryHandler"/>.
    /// </summary>
    /// <param name="runs">Repositório das execuções no banco do tenant.</param>
    /// <param name="proposals">Repositório das propostas, usado só para a referência de saída.</param>
    public GetAgentRunQueryHandler(IAgentRunRepository runs, IAgentProposalRepository proposals)
    {
        _runs = runs ?? throw new ArgumentNullException(nameof(runs));
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
    }

    /// <inheritdoc />
    public async Task<Result<AgentRunDto>> Handle(GetAgentRunQuery request, CancellationToken cancellationToken)
    {
        if (request.WorkspaceId == Guid.Empty)
        {
            return Result<AgentRunDto>.Failure(AgentsErrors.WorkspaceRequired);
        }

        if (request.RunId == Guid.Empty)
        {
            return Result<AgentRunDto>.Failure(AgentsErrors.RunNotFound);
        }

        var run = await _runs.GetByIdAsync(request.RunId, cancellationToken);
        if (run is null || run.WorkspaceId != request.WorkspaceId)
        {
            return Result<AgentRunDto>.Failure(AgentsErrors.RunNotFound);
        }

        var proposal = await _proposals.GetByRunIdAsync(run.Id, cancellationToken);
        return Result<AgentRunDto>.Success(AgentRunDto.From(run, proposal?.Id));
    }
}
