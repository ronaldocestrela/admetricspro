using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Posts;
using SocialPublishing.Application.Posts.DTOs;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Posts;

namespace SocialPublishing.Application.Ideation.Commands.AcceptMaterializedIdea;

/// <summary>
/// Aprova o post materializado quando o pacote de origem está Approved e a legenda já existe.
/// </summary>
public sealed class AcceptMaterializedIdeaCommandHandler
    : ICommandHandler<AcceptMaterializedIdeaCommand, OrganicPostDto>
{
    private readonly IOrganicPostRepository _posts;
    private readonly IContentIdeaPackRepository _packs;
    private readonly ISocialPublishingUnitOfWork _unitOfWork;

    /// <summary>
    /// Inicializa o handler.
    /// </summary>
    /// <param name="posts">Repositório de posts.</param>
    /// <param name="packs">Repositório dos pacotes.</param>
    /// <param name="unitOfWork">Unit of work do schema social.</param>
    public AcceptMaterializedIdeaCommandHandler(
        IOrganicPostRepository posts,
        IContentIdeaPackRepository packs,
        ISocialPublishingUnitOfWork unitOfWork)
    {
        _posts = posts ?? throw new ArgumentNullException(nameof(posts));
        _packs = packs ?? throw new ArgumentNullException(nameof(packs));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
    }

    /// <inheritdoc />
    public async Task<Result<OrganicPostDto>> Handle(
        AcceptMaterializedIdeaCommand request,
        CancellationToken cancellationToken)
    {
        var post = await _posts.GetByIdAsync(request.PostId, cancellationToken);
        if (post is null || post.WorkspaceId != request.WorkspaceId)
        {
            return Result<OrganicPostDto>.Failure(SocialErrors.PostNotFound);
        }

        if (post.IdeaId is null)
        {
            return Result<OrganicPostDto>.Failure(SocialErrors.IdeaNotApproved);
        }

        var pack = await _packs.GetByIdeaIdAsync(post.IdeaId.Value, cancellationToken);
        if (pack is null || pack.WorkspaceId != request.WorkspaceId || pack.Status != ContentIdeaPackStatus.Approved)
        {
            return Result<OrganicPostDto>.Failure(SocialErrors.IdeaNotApproved);
        }

        if (post.Status == OrganicPostStatus.Approved)
        {
            return Result<OrganicPostDto>.Success(OrganicPostMapping.ToDto(post));
        }

        var accepted = post.AcceptMaterializedIdea();
        if (accepted.IsFailure)
        {
            return Result<OrganicPostDto>.Failure(accepted.Error);
        }

        await _posts.UpdateAsync(post, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);
        return Result<OrganicPostDto>.Success(OrganicPostMapping.ToDto(post));
    }
}
