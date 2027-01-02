using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Abstractions;

namespace SocialPublishing.Application.Ideation.Commands.DiscardSocialIdeationPack;

/// <summary>
/// Apaga o pacote da corrida, se existir. Ausência é sucesso idempotente.
/// </summary>
public sealed class DiscardSocialIdeationPackCommandHandler : ICommandHandler<DiscardSocialIdeationPackCommand>
{
    private readonly IContentIdeaPackRepository _packs;
    private readonly ISocialPublishingUnitOfWork _unitOfWork;

    /// <summary>
    /// Inicializa o handler.
    /// </summary>
    /// <param name="packs">Repositório dos pacotes.</param>
    /// <param name="unitOfWork">Commit do schema social.</param>
    public DiscardSocialIdeationPackCommandHandler(
        IContentIdeaPackRepository packs,
        ISocialPublishingUnitOfWork unitOfWork)
    {
        _packs = packs ?? throw new ArgumentNullException(nameof(packs));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
    }

    /// <inheritdoc />
    public async Task<Result> Handle(DiscardSocialIdeationPackCommand request, CancellationToken cancellationToken)
    {
        var pack = await _packs.GetByRunIdAsync(request.RunId, cancellationToken);
        if (pack is null)
        {
            return Result.Success();
        }

        await _packs.DeleteAsync(pack, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);
        return Result.Success();
    }
}
