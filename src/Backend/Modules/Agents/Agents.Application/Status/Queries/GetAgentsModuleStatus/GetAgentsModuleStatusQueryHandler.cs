using Agents.Application.Abstractions;
using Agents.Application.Status.DTOs;
using Agents.Domain;
using Agents.Domain.Proposals;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Status.Queries.GetAgentsModuleStatus;

/// <summary>
/// Manipulador da consulta <see cref="GetAgentsModuleStatusQuery"/>.
/// </summary>
public sealed class GetAgentsModuleStatusQueryHandler : IQueryHandler<GetAgentsModuleStatusQuery, AgentsModuleStatusDto>
{
    private readonly IAgentRunRepository _runRepository;
    private readonly IAgentProposalRepository _proposalRepository;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="GetAgentsModuleStatusQueryHandler"/>.
    /// </summary>
    /// <param name="runRepository">Repositório de execuções.</param>
    /// <param name="proposalRepository">Repositório de propostas.</param>
    public GetAgentsModuleStatusQueryHandler(
        IAgentRunRepository runRepository,
        IAgentProposalRepository proposalRepository)
    {
        _runRepository = runRepository ?? throw new ArgumentNullException(nameof(runRepository));
        _proposalRepository = proposalRepository ?? throw new ArgumentNullException(nameof(proposalRepository));
    }

    /// <inheritdoc />
    public async Task<Result<AgentsModuleStatusDto>> Handle(
        GetAgentsModuleStatusQuery request,
        CancellationToken cancellationToken)
    {
        if (request.WorkspaceId == Guid.Empty)
        {
            return Result<AgentsModuleStatusDto>.Failure(AgentsErrors.WorkspaceRequired);
        }

        var runs = await _runRepository.CountByWorkspaceAsync(request.WorkspaceId, cancellationToken);
        var pendingApprovals = await _proposalRepository.CountByWorkspaceAndStatusAsync(
            request.WorkspaceId,
            ProposalStatus.PendingApproval,
            cancellationToken);

        return Result<AgentsModuleStatusDto>.Success(new AgentsModuleStatusDto(runs, pendingApprovals));
    }
}
