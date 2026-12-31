using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Ideation.DTOs;
using SocialPublishing.Application.Planning.Commands.GenerateSlotCopy;
using SocialPublishing.Application.Planning.Copy;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Posts;

namespace SocialPublishing.Application.Ideation.Commands.MaterializeIdeaPack;

/// <summary>
/// Cria um OrganicPost em Draft por ideia ativa, com commit por ideia e idempotência por ideaId.
/// </summary>
public sealed class MaterializeIdeaPackCommandHandler
    : ICommandHandler<MaterializeIdeaPackCommand, MaterializedIdeaPackDto>
{
    private const int PlannerLocalHour = 10;

    private readonly IContentIdeaPackRepository _packs;
    private readonly IContentIdeaPackMaterializationRepository _materializations;
    private readonly IOrganicConnectionRepository _connections;
    private readonly IOrganicPostRepository _posts;
    private readonly ISocialPublishingUnitOfWork _unitOfWork;
    private readonly ICommandBus _sender;

    /// <summary>
    /// Inicializa o handler.
    /// </summary>
    public MaterializeIdeaPackCommandHandler(
        IContentIdeaPackRepository packs,
        IContentIdeaPackMaterializationRepository materializations,
        IOrganicConnectionRepository connections,
        IOrganicPostRepository posts,
        ISocialPublishingUnitOfWork unitOfWork,
        ICommandBus sender)
    {
        _packs = packs ?? throw new ArgumentNullException(nameof(packs));
        _materializations = materializations ?? throw new ArgumentNullException(nameof(materializations));
        _connections = connections ?? throw new ArgumentNullException(nameof(connections));
        _posts = posts ?? throw new ArgumentNullException(nameof(posts));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _sender = sender ?? throw new ArgumentNullException(nameof(sender));
    }

    /// <inheritdoc />
    public async Task<Result<MaterializedIdeaPackDto>> Handle(
        MaterializeIdeaPackCommand request,
        CancellationToken cancellationToken)
    {
        var pack = await _packs.GetByIdAsync(request.PackId, cancellationToken);
        if (pack is null || pack.WorkspaceId != request.WorkspaceId)
        {
            return Result<MaterializedIdeaPackDto>.Failure(SocialErrors.IdeaPackNotFound);
        }

        if (pack.Status != ContentIdeaPackStatus.Approved)
        {
            return Result<MaterializedIdeaPackDto>.Failure(SocialErrors.InvalidTransition);
        }

        var snapshot = await _materializations.GetByPackIdAsync(pack.Id, cancellationToken);
        if (snapshot is null)
        {
            var started = ContentIdeaPackMaterialization.Start(pack.Id, pack.WorkspaceId);
            if (started.IsFailure)
            {
                return Result<MaterializedIdeaPackDto>.Failure(started.Error);
            }

            snapshot = started.Value;
            await _materializations.AddAsync(snapshot, cancellationToken);
            await _unitOfWork.CommitAsync(cancellationToken);
        }
        else if (snapshot.FailedIdeas.Count == 0 && snapshot.CreatedPostIds.Count > 0)
        {
            return Result<MaterializedIdeaPackDto>.Success(ToDto(pack.Id, snapshot));
        }

        var connections = await _connections.ListByWorkspaceAsync(pack.WorkspaceId, cancellationToken);
        var failed = new List<ContentIdeaPackFailedIdea>();

        foreach (var idea in pack.ActiveIdeas)
        {
            var existing = await _posts.GetByIdeaIdAsync(idea.Id, cancellationToken);
            if (existing is not null)
            {
                snapshot.RecordCreatedPost(existing.Id);
                continue;
            }

            var utcInstant = idea.LocalDate.ToDateTime(new TimeOnly(PlannerLocalHour, 0), DateTimeKind.Unspecified);
            var copy = await _sender.SendAsync(
                new GenerateSlotCopyCommand(
                    pack.WorkspaceId,
                    idea.LocalDate,
                    utcInstant,
                    idea.Pillar,
                    idea.Platform,
                    idea.Format,
                    idea.Hook,
                    idea.Cta,
                    BuildScript(idea),
                    idea.VisualDirection),
                cancellationToken);
            if (copy.IsFailure)
            {
                failed.Add(ToFailed(idea, copy.Error));
                continue;
            }

            var composed = EditorialCaptionComposer.Compose(
                idea.Platform,
                idea.Format,
                copy.Value.Caption,
                copy.Value.HashtagGroups);
            if (composed.IsFailure)
            {
                failed.Add(ToFailed(idea, composed.Error));
                continue;
            }

            var connection = connections
                .Where(c => c.Status == OrganicConnectionStatus.Active && c.Platform == idea.Platform)
                .OrderByDescending(c => c.CreatedAtUtc)
                .FirstOrDefault();

            var localScheduled = new DateTime(
                idea.LocalDate.Year,
                idea.LocalDate.Month,
                idea.LocalDate.Day,
                PlannerLocalHour,
                0,
                0,
                DateTimeKind.Unspecified);

            var postResult = OrganicPost.CreateEditorialDraft(
                pack.WorkspaceId,
                connection?.Id ?? Guid.Empty,
                idea.Platform,
                idea.Format,
                idea.Pillar,
                composed.Value,
                localScheduled,
                pack.TimeZoneId,
                idea.Id);
            if (postResult.IsFailure)
            {
                failed.Add(ToFailed(idea, postResult.Error));
                continue;
            }

            await _posts.AddAsync(postResult.Value, cancellationToken);
            snapshot.RecordCreatedPost(postResult.Value.Id);
            snapshot.ReplaceFailedIdeas(failed);
            await _materializations.UpdateAsync(snapshot, cancellationToken);
            await _unitOfWork.CommitAsync(cancellationToken);
        }

        snapshot.ReplaceFailedIdeas(failed);
        await _materializations.UpdateAsync(snapshot, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);
        return Result<MaterializedIdeaPackDto>.Success(ToDto(pack.Id, snapshot));
    }

    private static string? BuildScript(ContentIdea idea)
    {
        if (idea.Scenes.Count > 0)
        {
            return string.Join(" | ", idea.Scenes.Select(scene => scene.Text));
        }

        if (idea.Slides.Count > 0)
        {
            return string.Join(" | ", idea.Slides.Select(slide => $"{slide.Title}: {slide.VisualDirection}"));
        }

        return idea.VisualDirection;
    }

    private static ContentIdeaPackFailedIdea ToFailed(ContentIdea idea, Error error) =>
        new(idea.Id, idea.LocalDate, idea.Pillar, idea.Platform, idea.Format, error.Code, error.Description);

    private static MaterializedIdeaPackDto ToDto(Guid packId, ContentIdeaPackMaterialization snapshot) =>
        new(
            packId,
            snapshot.CreatedPostIds,
            snapshot.FailedIdeas.Select(item => new FailedIdeaSlotDto(
                item.IdeaId,
                item.LocalDate,
                item.ErrorCode,
                item.ErrorDescription)).ToList());
}
