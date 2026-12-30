using Agents.Application.Abstractions;
using Agents.Contracts.Strategy;
using Agents.Domain;
using Agents.Domain.Runs;
using Agents.Domain.Strategy;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Strategy.Queries.GetCurrentStrategy;

/// <summary>
/// Manipulador da consulta <see cref="GetCurrentStrategyQuery"/>.
/// </summary>
public sealed class GetCurrentStrategyQueryHandler
    : IQueryHandler<GetCurrentStrategyQuery, CurrentStrategyDto>
{
    private readonly IAgentProposalRepository _proposals;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="GetCurrentStrategyQueryHandler"/>.
    /// </summary>
    /// <param name="proposals">Repositório das propostas no banco do tenant.</param>
    public GetCurrentStrategyQueryHandler(IAgentProposalRepository proposals)
    {
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
    }

    /// <inheritdoc />
    public async Task<Result<CurrentStrategyDto>> Handle(
        GetCurrentStrategyQuery request,
        CancellationToken cancellationToken)
    {
        if (request.WorkspaceId == Guid.Empty)
        {
            return Result<CurrentStrategyDto>.Failure(AgentsErrors.WorkspaceRequired);
        }

        var current = await _proposals.GetCurrentApprovedByWorkspaceAndKindAsync(
            request.WorkspaceId,
            AgentKind.Strategist,
            cancellationToken);
        if (current is null)
        {
            return Result<CurrentStrategyDto>.Failure(AgentsErrors.ProposalNotFound);
        }

        var document = DigitalStrategyDocument.Create(current.PayloadJson);
        if (document.IsFailure)
        {
            return Result<CurrentStrategyDto>.Failure(document.Error);
        }

        return Result<CurrentStrategyDto>.Success(CurrentStrategyDtoMapper.ToDto(current, document.Value));
    }
}
