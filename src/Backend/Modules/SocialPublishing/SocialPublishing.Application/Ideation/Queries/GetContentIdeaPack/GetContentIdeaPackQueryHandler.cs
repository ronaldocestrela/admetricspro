using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Ideation.DTOs;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Ideation;

namespace SocialPublishing.Application.Ideation.Queries.GetContentIdeaPack;

/// <summary>
/// Mapeia o agregado para o DTO de leitura.
/// </summary>
public sealed class GetContentIdeaPackQueryHandler : IQueryHandler<GetContentIdeaPackQuery, ContentIdeaPackDto>
{
    private readonly IContentIdeaPackRepository _packs;
    private readonly IContentIdeaPackMaterializationRepository _materializations;

    /// <summary>
    /// Inicializa o handler.
    /// </summary>
    /// <param name="packs">Repositório dos pacotes.</param>
    /// <param name="materializations">Snapshot de materialização, quando existir.</param>
    public GetContentIdeaPackQueryHandler(
        IContentIdeaPackRepository packs,
        IContentIdeaPackMaterializationRepository materializations)
    {
        _packs = packs ?? throw new ArgumentNullException(nameof(packs));
        _materializations = materializations ?? throw new ArgumentNullException(nameof(materializations));
    }

    /// <inheritdoc />
    public async Task<Result<ContentIdeaPackDto>> Handle(
        GetContentIdeaPackQuery request,
        CancellationToken cancellationToken)
    {
        if (request.WorkspaceId == Guid.Empty || request.PackId == Guid.Empty)
        {
            return Result<ContentIdeaPackDto>.Failure(SocialErrors.IdeaPackNotFound);
        }

        var pack = await _packs.GetByIdAsync(request.PackId, cancellationToken);
        if (pack is null || pack.WorkspaceId != request.WorkspaceId)
        {
            return Result<ContentIdeaPackDto>.Failure(SocialErrors.IdeaPackNotFound);
        }

        var snapshot = await _materializations.GetByPackIdAsync(pack.Id, cancellationToken);
        return Result<ContentIdeaPackDto>.Success(ContentIdeaPackDtoMapper.ToDto(pack, snapshot));
    }
}

/// <summary>
/// Projeta o agregado no DTO público.
/// </summary>
public static class ContentIdeaPackDtoMapper
{
    /// <summary>
    /// Converte o pacote e as ideias.
    /// </summary>
    /// <param name="pack">Agregado persistido.</param>
    /// <param name="materialization">Snapshot de materialização, quando existir.</param>
    /// <returns>DTO sem prompt.</returns>
    public static ContentIdeaPackDto ToDto(
        ContentIdeaPack pack,
        ContentIdeaPackMaterialization? materialization = null) =>
        new(
            pack.Id,
            pack.WorkspaceId,
            pack.RunId,
            pack.StrategyProposalId,
            pack.RangeStart,
            pack.RangeEnd,
            pack.TimeZoneId,
            pack.PostsPerWeek,
            pack.Status,
            pack.Ideas.Select(idea => new ContentIdeaDto(
                idea.Id,
                idea.LocalDate,
                idea.Platform,
                idea.Format,
                idea.Pillar,
                idea.Hook,
                idea.Angle,
                idea.Cta,
                idea.StrategyProposalId,
                idea.StrategyCitation,
                idea.VisualDirection,
                idea.Scenes,
                idea.Slides,
                idea.Dropped)).ToList(),
            materialization?.CreatedPostIds,
            materialization?.FailedIdeas.Select(item => new FailedIdeaSlotDto(
                item.IdeaId,
                item.LocalDate,
                item.ErrorCode,
                item.ErrorDescription)).ToList());
}
