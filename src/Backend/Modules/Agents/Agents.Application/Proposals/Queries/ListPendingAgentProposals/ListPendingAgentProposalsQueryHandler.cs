using Agents.Application.Abstractions;
using Agents.Application.Proposals.DTOs;
using Agents.Domain;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Proposals.Queries.ListPendingAgentProposals;

/// <summary>
/// Manipulador da consulta <see cref="ListPendingAgentProposalsQuery"/>.
/// </summary>
public sealed class ListPendingAgentProposalsQueryHandler
    : IQueryHandler<ListPendingAgentProposalsQuery, IReadOnlyList<PendingAgentProposalDto>>
{
    private readonly IAgentProposalRepository _proposals;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="ListPendingAgentProposalsQueryHandler"/>.
    /// </summary>
    /// <param name="proposals">Repositório das propostas no banco do tenant.</param>
    public ListPendingAgentProposalsQueryHandler(IAgentProposalRepository proposals)
    {
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<PendingAgentProposalDto>>> Handle(
        ListPendingAgentProposalsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.WorkspaceId == Guid.Empty)
        {
            return Result<IReadOnlyList<PendingAgentProposalDto>>.Failure(AgentsErrors.WorkspaceRequired);
        }

        var listed = await _proposals.ListPendingByWorkspaceAsync(request.WorkspaceId, cancellationToken);
        IReadOnlyList<PendingAgentProposalDto> pending = listed
            .OrderByDescending(proposal => proposal.Version)
            .ThenByDescending(proposal => proposal.Id)
            .Select(PendingAgentProposalDto.From)
            .ToList();

        return Result<IReadOnlyList<PendingAgentProposalDto>>.Success(pending);
    }
}
