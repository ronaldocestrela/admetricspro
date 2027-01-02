using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Ideation.DTOs;
using SocialPublishing.Application.Ideation.Queries.GetContentIdeaPack;
using SocialPublishing.Domain;

namespace SocialPublishing.Application.Ideation.Queries.ListContentIdeaPacks;

/// <summary>
/// Handler da listagem de pacotes de ideias por intervalo civil.
/// </summary>
public sealed class ListContentIdeaPacksQueryHandler
    : IQueryHandler<ListContentIdeaPacksQuery, IReadOnlyList<ContentIdeaPackDto>>
{
    private readonly IContentIdeaPackRepository _packs;
    private readonly IContentIdeaPackMaterializationRepository _materializations;

    /// <summary>
    /// Inicializa o handler.
    /// </summary>
    /// <param name="packs">Repositório dos pacotes.</param>
    /// <param name="materializations">Snapshots de materialização.</param>
    public ListContentIdeaPacksQueryHandler(
        IContentIdeaPackRepository packs,
        IContentIdeaPackMaterializationRepository materializations)
    {
        _packs = packs ?? throw new ArgumentNullException(nameof(packs));
        _materializations = materializations ?? throw new ArgumentNullException(nameof(materializations));
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<ContentIdeaPackDto>>> Handle(
        ListContentIdeaPacksQuery request,
        CancellationToken cancellationToken)
    {
        if (request.WorkspaceId == Guid.Empty)
        {
            return Result<IReadOnlyList<ContentIdeaPackDto>>.Failure(SocialErrors.WorkspaceRequired);
        }

        if (request.To < request.From)
        {
            return Result<IReadOnlyList<ContentIdeaPackDto>>.Failure(SocialErrors.PostsRangeInvalid);
        }

        var packs = await _packs.ListByWorkspaceAndRangeAsync(
            request.WorkspaceId,
            request.From,
            request.To,
            cancellationToken);

        var dtos = new List<ContentIdeaPackDto>(packs.Count);
        foreach (var pack in packs.OrderBy(item => item.RangeStart).ThenBy(item => item.CreatedAtUtc))
        {
            var snapshot = await _materializations.GetByPackIdAsync(pack.Id, cancellationToken);
            dtos.Add(ContentIdeaPackDtoMapper.ToDto(pack, snapshot));
        }

        return Result<IReadOnlyList<ContentIdeaPackDto>>.Success(dtos);
    }
}
