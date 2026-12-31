using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Ideation.Commands.MaterializeIdeaPack;
using SocialPublishing.Application.Ideation.DTOs;

namespace SocialPublishing.Application.Ideation.Commands.MaterializeIdeaPackByAgency;

/// <summary>
/// Encaminha o retry autenticado ao comando interno de materialização.
/// </summary>
public sealed class MaterializeIdeaPackByAgencyCommandHandler
    : ICommandHandler<MaterializeIdeaPackByAgencyCommand, MaterializedIdeaPackDto>
{
    private readonly ICommandBus _sender;

    /// <summary>
    /// Inicializa o handler.
    /// </summary>
    /// <param name="sender">Barramento in-process.</param>
    public MaterializeIdeaPackByAgencyCommandHandler(ICommandBus sender)
    {
        _sender = sender ?? throw new ArgumentNullException(nameof(sender));
    }

    /// <inheritdoc />
    public Task<Result<MaterializedIdeaPackDto>> Handle(
        MaterializeIdeaPackByAgencyCommand request,
        CancellationToken cancellationToken) =>
        _sender.SendAsync(new MaterializeIdeaPackCommand(request.WorkspaceId, request.PackId), cancellationToken);
}
