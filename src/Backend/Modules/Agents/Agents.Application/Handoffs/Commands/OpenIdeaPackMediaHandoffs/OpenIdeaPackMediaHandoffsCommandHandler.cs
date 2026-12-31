using Agents.Application.Abstractions;
using Agents.Domain.Handoffs;
using Agents.Domain.Runs;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Handoffs.Commands.OpenIdeaPackMediaHandoffs;

/// <summary>
/// Abre handoffs vigentes de mídia de forma idempotente, sem aposentar os da estratégia.
/// </summary>
public sealed class OpenIdeaPackMediaHandoffsCommandHandler : ICommandHandler<OpenIdeaPackMediaHandoffsCommand>
{
    private readonly IAgentHandoffRepository _handoffs;
    private readonly IAgentsUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Inicializa o handler.
    /// </summary>
    public OpenIdeaPackMediaHandoffsCommandHandler(
        IAgentHandoffRepository handoffs,
        IAgentsUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _handoffs = handoffs ?? throw new ArgumentNullException(nameof(handoffs));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    /// <inheritdoc />
    public async Task<Result> Handle(OpenIdeaPackMediaHandoffsCommand request, CancellationToken cancellationToken)
    {
        var opened = AgentHandoff.OpenFromApprovedIdeaPack(
            request.WorkspaceId,
            request.SourceProposalId,
            request.IncludeImage,
            request.IncludeVideo,
            _timeProvider.GetUtcNow().UtcDateTime);
        if (opened.IsFailure)
        {
            return Result.Failure(opened.Error);
        }

        foreach (var handoff in opened.Value)
        {
            var current = await _handoffs.GetCurrentByWorkspaceAndDestinationAsync(
                request.WorkspaceId,
                handoff.DestinationKind,
                cancellationToken);
            if (current is not null)
            {
                continue;
            }

            await _handoffs.AddAsync(handoff, cancellationToken);
        }

        await _unitOfWork.CommitAsync(cancellationToken);
        return Result.Success();
    }
}
