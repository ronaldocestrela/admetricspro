using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Ideation.DTOs;
using SocialPublishing.Application.Ideation.Queries.GetContentIdeaPack;
using SocialPublishing.Domain;

namespace SocialPublishing.Application.Ideation.Queries.GetContentIdeaPackByRun;

/// <summary>
/// Resolve <c>runId</c> para o pacote persistido.
/// </summary>
public sealed class GetContentIdeaPackByRunQueryHandler
    : IQueryHandler<GetContentIdeaPackByRunQuery, ContentIdeaPackDto>
{
    private readonly IContentIdeaPackRepository _packs;
    private readonly IContentIdeaPackMaterializationRepository _materializations;

    /// <summary>
    /// Inicializa o handler.
    /// </summary>
    /// <param name="packs">Repositório dos pacotes.</param>
    /// <param name="materializations">Snapshot de materialização, quando existir.</param>
    public GetContentIdeaPackByRunQueryHandler(
        IContentIdeaPackRepository packs,
        IContentIdeaPackMaterializationRepository materializations)
    {
        _packs = packs ?? throw new ArgumentNullException(nameof(packs));
        _materializations = materializations ?? throw new ArgumentNullException(nameof(materializations));
    }

    /// <inheritdoc />
    public async Task<Result<ContentIdeaPackDto>> Handle(
        GetContentIdeaPackByRunQuery request,
        CancellationToken cancellationToken)
    {
        if (request.WorkspaceId == Guid.Empty || request.RunId == Guid.Empty)
        {
            return Result<ContentIdeaPackDto>.Failure(SocialErrors.IdeaPackNotFound);
        }

        var pack = await _packs.GetByRunIdAsync(request.RunId, cancellationToken);
        if (pack is null || pack.WorkspaceId != request.WorkspaceId)
        {
            return Result<ContentIdeaPackDto>.Failure(SocialErrors.IdeaPackNotFound);
        }

        var snapshot = await _materializations.GetByPackIdAsync(pack.Id, cancellationToken);
        return Result<ContentIdeaPackDto>.Success(ContentIdeaPackDtoMapper.ToDto(pack, snapshot));
    }
}
