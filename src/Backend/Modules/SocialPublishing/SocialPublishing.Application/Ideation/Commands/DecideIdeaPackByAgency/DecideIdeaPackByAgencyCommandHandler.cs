using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Ideation.Commands.DecideIdeaPack;
using SocialPublishing.Application.Ideation.DTOs;

namespace SocialPublishing.Application.Ideation.Commands.DecideIdeaPackByAgency;

/// <summary>
/// Encaminha a decisão autenticada ao comando único do pacote.
/// </summary>
public sealed class DecideIdeaPackByAgencyCommandHandler
    : ICommandHandler<DecideIdeaPackByAgencyCommand, IdeaPackMutationDto>
{
    private readonly ICommandBus _sender;

    /// <summary>
    /// Inicializa o handler.
    /// </summary>
    /// <param name="sender">Barramento in-process.</param>
    public DecideIdeaPackByAgencyCommandHandler(ICommandBus sender)
    {
        _sender = sender ?? throw new ArgumentNullException(nameof(sender));
    }

    /// <inheritdoc />
    public Task<Result<IdeaPackMutationDto>> Handle(
        DecideIdeaPackByAgencyCommand request,
        CancellationToken cancellationToken) =>
        _sender.SendAsync(
            new DecideIdeaPackCommand(
                request.WorkspaceId,
                request.PackId,
                request.Decision,
                request.Comment,
                FromPublicPortal: false),
            cancellationToken);
}
