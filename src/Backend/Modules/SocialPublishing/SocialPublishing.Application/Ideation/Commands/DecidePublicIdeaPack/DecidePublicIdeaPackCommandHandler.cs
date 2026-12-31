using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Ideation.Commands.DecideIdeaPack;
using SocialPublishing.Application.Ideation.DTOs;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Approvals;

namespace SocialPublishing.Application.Ideation.Commands.DecidePublicIdeaPack;

/// <summary>
/// Valida o token e delega ao mesmo comando de decisão do pacote.
/// </summary>
public sealed class DecidePublicIdeaPackCommandHandler
    : ICommandHandler<DecidePublicIdeaPackCommand, IdeaPackMutationDto>
{
    private readonly IApprovalLinkRepository _approvalLinks;
    private readonly IContentIdeaPackRepository _packs;
    private readonly ICommandBus _sender;
    private readonly ITenantContextAccessor _tenantContextAccessor;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Inicializa o handler.
    /// </summary>
    public DecidePublicIdeaPackCommandHandler(
        IApprovalLinkRepository approvalLinks,
        IContentIdeaPackRepository packs,
        ICommandBus sender,
        ITenantContextAccessor tenantContextAccessor,
        TimeProvider timeProvider)
    {
        _approvalLinks = approvalLinks ?? throw new ArgumentNullException(nameof(approvalLinks));
        _packs = packs ?? throw new ArgumentNullException(nameof(packs));
        _sender = sender ?? throw new ArgumentNullException(nameof(sender));
        _tenantContextAccessor = tenantContextAccessor ?? throw new ArgumentNullException(nameof(tenantContextAccessor));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    /// <inheritdoc />
    public async Task<Result<IdeaPackMutationDto>> Handle(
        DecidePublicIdeaPackCommand request,
        CancellationToken cancellationToken)
    {
        if (_tenantContextAccessor.TenantContext is null || !_tenantContextAccessor.TenantContext.IsResolved)
        {
            return Result<IdeaPackMutationDto>.Failure(SocialErrors.TenantRequired);
        }

        var tokenHash = ApprovalTokenHasher.TryHashPlainToken(request.PlainToken, out _);
        if (tokenHash is null)
        {
            return Result<IdeaPackMutationDto>.Failure(SocialErrors.ApprovalTokenInvalid);
        }

        var link = await _approvalLinks.GetByTokenHashAsync(tokenHash, cancellationToken);
        if (link is null || !link.IsActiveAt(_timeProvider.GetUtcNow().UtcDateTime))
        {
            return Result<IdeaPackMutationDto>.Failure(SocialErrors.ApprovalTokenInvalid);
        }

        var pack = await _packs.GetByIdAsync(request.PackId, cancellationToken);
        if (pack is null || pack.WorkspaceId != link.WorkspaceId)
        {
            return Result<IdeaPackMutationDto>.Failure(SocialErrors.IdeaPackNotFound);
        }

        return await _sender.SendAsync(
            new DecideIdeaPackCommand(link.WorkspaceId, pack.Id, request.Decision, request.Comment, FromPublicPortal: true),
            cancellationToken);
    }
}
