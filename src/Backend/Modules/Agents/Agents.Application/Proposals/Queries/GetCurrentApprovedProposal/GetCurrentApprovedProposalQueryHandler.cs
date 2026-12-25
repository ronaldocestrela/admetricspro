using Agents.Application.Abstractions;
using Agents.Application.Proposals.DTOs;
using Agents.Domain;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Proposals.Queries.GetCurrentApprovedProposal;

/// <summary>
/// Manipulador da consulta <see cref="GetCurrentApprovedProposalQuery"/>.
/// </summary>
public sealed class GetCurrentApprovedProposalQueryHandler
    : IQueryHandler<GetCurrentApprovedProposalQuery, CurrentApprovedProposalDto>
{
    private readonly IAgentProposalRepository _proposals;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="GetCurrentApprovedProposalQueryHandler"/>.
    /// </summary>
    /// <param name="proposals">Repositório das propostas no banco do tenant.</param>
    public GetCurrentApprovedProposalQueryHandler(IAgentProposalRepository proposals)
    {
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
    }

    /// <inheritdoc />
    public async Task<Result<CurrentApprovedProposalDto>> Handle(
        GetCurrentApprovedProposalQuery request,
        CancellationToken cancellationToken)
    {
        if (request.WorkspaceId == Guid.Empty)
        {
            return Result<CurrentApprovedProposalDto>.Failure(AgentsErrors.WorkspaceRequired);
        }

        var current = await _proposals.GetCurrentApprovedByWorkspaceAndKindAsync(
            request.WorkspaceId,
            request.AgentKind,
            cancellationToken);
        if (current is null)
        {
            return Result<CurrentApprovedProposalDto>.Failure(AgentsErrors.ProposalNotFound);
        }

        return Result<CurrentApprovedProposalDto>.Success(CurrentApprovedProposalDto.From(current));
    }
}
