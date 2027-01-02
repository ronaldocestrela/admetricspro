using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Ideation.DTOs;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Approvals;

namespace SocialPublishing.Application.Ideation.Commands.SubmitIdeaPack;

/// <summary>
/// Transiciona o pacote para PendingApproval e garante um ApprovalLink ativo.
/// </summary>
public sealed class SubmitIdeaPackCommandHandler : ICommandHandler<SubmitIdeaPackCommand, IdeaPackSubmittedDto>
{
    private const int DefaultLinkDays = 14;

    private readonly IContentIdeaPackRepository _packs;
    private readonly IApprovalLinkRepository _approvalLinks;
    private readonly ISocialPublishingUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Inicializa o handler.
    /// </summary>
    public SubmitIdeaPackCommandHandler(
        IContentIdeaPackRepository packs,
        IApprovalLinkRepository approvalLinks,
        ISocialPublishingUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _packs = packs ?? throw new ArgumentNullException(nameof(packs));
        _approvalLinks = approvalLinks ?? throw new ArgumentNullException(nameof(approvalLinks));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    /// <inheritdoc />
    public async Task<Result<IdeaPackSubmittedDto>> Handle(
        SubmitIdeaPackCommand request,
        CancellationToken cancellationToken)
    {
        var pack = await _packs.GetByIdForUpdateAsync(request.PackId, cancellationToken);
        if (pack is null || pack.WorkspaceId != request.WorkspaceId)
        {
            return Result<IdeaPackSubmittedDto>.Failure(SocialErrors.IdeaPackNotFound);
        }

        var submitted = pack.SubmitForApproval();
        if (submitted.IsFailure)
        {
            return Result<IdeaPackSubmittedDto>.Failure(submitted.Error);
        }

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var active = await _approvalLinks.GetActiveByWorkspaceAsync(pack.WorkspaceId, now, cancellationToken);
        string? plainToken = null;
        DateTime? expiresAtUtc = null;
        string? relativePath = null;

        if (active is null)
        {
            plainToken = ApprovalTokenHasher.GeneratePlainToken(out var tokenBytes);
            var tokenHash = ApprovalTokenHasher.HashBytes(tokenBytes);
            expiresAtUtc = now.AddDays(DefaultLinkDays);
            var created = ApprovalLink.Create(pack.WorkspaceId, tokenHash, expiresAtUtc.Value, now);
            if (created.IsFailure)
            {
                return Result<IdeaPackSubmittedDto>.Failure(created.Error);
            }

            await _approvalLinks.AddAsync(created.Value, cancellationToken);
            relativePath = $"/approve/{plainToken}";
        }

        await _packs.UpdateAsync(pack, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);
        return Result<IdeaPackSubmittedDto>.Success(
            new IdeaPackSubmittedDto(pack.Id, pack.Status, plainToken, expiresAtUtc, relativePath));
    }
}
