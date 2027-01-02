using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Application.Storage;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Planning.Videos;
using SocialPublishing.Application.Posts.DTOs;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Posts;

namespace SocialPublishing.Application.Posts.Commands.GeneratePostVideo;

/// <summary>
/// Orquestra geração de vídeo IA, persistência no armazenamento orgânico, sonda e anexação ao post aprovado.
/// </summary>
public sealed class GeneratePostVideoCommandHandler
    : ICommandHandler<GeneratePostVideoCommand, OrganicPostDto>
{
    private readonly IOrganicPostRepository _postRepository;
    private readonly IBrandVoiceRepository _brandVoiceRepository;
    private readonly ISocialVideoGenerator _videoGenerator;
    private readonly IMediaProbe _mediaProbe;
    private readonly IBrandLogoStore _brandLogoStore;
    private readonly IOrganicMediaStore _mediaStore;
    private readonly IOrganicMediaPublicUrlResolver _mediaPublicUrlResolver;
    private readonly ISocialPublishingUnitOfWork _unitOfWork;
    private readonly ITenantContextAccessor _tenantContextAccessor;
    private readonly ICurrentUserContext _currentUserContext;
    private readonly IContentIdeaPackRepository _packs;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="GeneratePostVideoCommandHandler"/>.
    /// </summary>
    /// <param name="postRepository">Repositório de posts.</param>
    /// <param name="brandVoiceRepository">Repositório do Brand Voice.</param>
    /// <param name="videoGenerator">Porta do provedor de vídeo.</param>
    /// <param name="mediaProbe">Sonda de dimensões e duração.</param>
    /// <param name="brandLogoStore">Leitura do logo da marca.</param>
    /// <param name="mediaStore">Armazenamento orgânico.</param>
    /// <param name="mediaPublicUrlResolver">URL pública da mídia.</param>
    /// <param name="unitOfWork">Commit do schema social.</param>
    /// <param name="tenantContextAccessor">Tenant da requisição.</param>
    /// <param name="currentUserContext">Usuário autenticado no caminho HTTP legado do comando.</param>
    /// <param name="packs">Repositório dos pacotes de ideia.</param>
    public GeneratePostVideoCommandHandler(
        IOrganicPostRepository postRepository,
        IBrandVoiceRepository brandVoiceRepository,
        ISocialVideoGenerator videoGenerator,
        IMediaProbe mediaProbe,
        IBrandLogoStore brandLogoStore,
        IOrganicMediaStore mediaStore,
        IOrganicMediaPublicUrlResolver mediaPublicUrlResolver,
        ISocialPublishingUnitOfWork unitOfWork,
        ITenantContextAccessor tenantContextAccessor,
        ICurrentUserContext currentUserContext,
        IContentIdeaPackRepository packs)
    {
        _postRepository = postRepository ?? throw new ArgumentNullException(nameof(postRepository));
        _brandVoiceRepository = brandVoiceRepository ?? throw new ArgumentNullException(nameof(brandVoiceRepository));
        _videoGenerator = videoGenerator ?? throw new ArgumentNullException(nameof(videoGenerator));
        _mediaProbe = mediaProbe ?? throw new ArgumentNullException(nameof(mediaProbe));
        _brandLogoStore = brandLogoStore ?? throw new ArgumentNullException(nameof(brandLogoStore));
        _mediaStore = mediaStore ?? throw new ArgumentNullException(nameof(mediaStore));
        _mediaPublicUrlResolver = mediaPublicUrlResolver ?? throw new ArgumentNullException(nameof(mediaPublicUrlResolver));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _tenantContextAccessor = tenantContextAccessor ?? throw new ArgumentNullException(nameof(tenantContextAccessor));
        _currentUserContext = currentUserContext ?? throw new ArgumentNullException(nameof(currentUserContext));
        _packs = packs ?? throw new ArgumentNullException(nameof(packs));
    }

    /// <inheritdoc />
    public async Task<Result<OrganicPostDto>> Handle(GeneratePostVideoCommand request, CancellationToken cancellationToken)
    {
        var loadResult = await OrganicPostCommandSupport.LoadPostAsync(
            request.WorkspaceId,
            request.PostId,
            _postRepository,
            _tenantContextAccessor,
            _currentUserContext,
            cancellationToken);
        if (loadResult.IsFailure)
        {
            return Result<OrganicPostDto>.Failure(loadResult.Error);
        }

        return await GenerateAsync(loadResult.Value, cancellationToken);
    }

    /// <summary>
    /// Gera a mídia do post já carregado, sem RBAC de usuário. Usado pela corrida <c>VideoGeneration</c>.
    /// </summary>
    /// <param name="workspaceId">Workspace dono.</param>
    /// <param name="postId">Post aprovado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Post com mídia anexada ou falha de negócio.</returns>
    public async Task<Result<OrganicPostDto>> ExecuteWithoutUserAsync(
        Guid workspaceId,
        Guid postId,
        CancellationToken cancellationToken)
    {
        if (_tenantContextAccessor.TenantContext is null)
        {
            return Result<OrganicPostDto>.Failure(SocialErrors.TenantRequired);
        }

        var post = await _postRepository.GetByIdAsync(postId, cancellationToken);
        if (post is null || post.WorkspaceId != workspaceId)
        {
            return Result<OrganicPostDto>.Failure(SocialErrors.PostNotFound);
        }

        return await GenerateAsync(post, cancellationToken);
    }

    private async Task<Result<OrganicPostDto>> GenerateAsync(OrganicPost post, CancellationToken cancellationToken)
    {
        if (post.Status != OrganicPostStatus.Approved)
        {
            return Result<OrganicPostDto>.Failure(
                post.IdeaId is not null ? SocialErrors.IdeaNotApproved : SocialErrors.InvalidTransition);
        }

        if (post.Format is not (OrganicPostFormat.Reel or OrganicPostFormat.TikTokVideo or OrganicPostFormat.StoryVideo))
        {
            return Result<OrganicPostDto>.Failure(SocialErrors.VideoGenerationFormatUnsupported);
        }

        ContentIdea? idea = null;
        if (post.IdeaId is Guid ideaId)
        {
            var pack = await _packs.GetByIdeaIdAsync(ideaId, cancellationToken);
            if (pack is null || pack.Status != ContentIdeaPackStatus.Approved)
            {
                return Result<OrganicPostDto>.Failure(SocialErrors.IdeaNotApproved);
            }

            idea = pack.Ideas.FirstOrDefault(item => item.Id == ideaId && !item.Dropped);
            if (idea is null)
            {
                return Result<OrganicPostDto>.Failure(SocialErrors.IdeaNotApproved);
            }
        }

        var brandVoice = await _brandVoiceRepository.GetByWorkspaceAsync(post.WorkspaceId, cancellationToken);
        if (brandVoice is null)
        {
            return Result<OrganicPostDto>.Failure(SocialErrors.BrandVoiceNotFound);
        }

        var logo = await LoadLogoAsync(brandVoice, cancellationToken);
        if (logo.IsFailure)
        {
            return Result<OrganicPostDto>.Failure(logo.Error);
        }

        var brief = VideoBriefBuilder.Build(brandVoice, post, idea, logo.Value.Bytes, logo.Value.Mime);
        if (brief.IsFailure)
        {
            return Result<OrganicPostDto>.Failure(brief.Error);
        }

        var tenantId = _tenantContextAccessor.TenantContext!.TenantId;
        if (tenantId is null || tenantId == Guid.Empty)
        {
            return Result<OrganicPostDto>.Failure(SocialErrors.TenantRequired);
        }

        var generated = await _videoGenerator.GenerateAsync(brief.Value, cancellationToken);
        if (generated.IsFailure)
        {
            return Result<OrganicPostDto>.Failure(generated.Error);
        }

        var previousObjectKeys = post.Media
            .Select(m => m.ObjectKey)
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Select(k => k!)
            .ToList();

        var assetId = Guid.NewGuid();
        string? durableKey = null;
        try
        {
            await using var content = new MemoryStream(generated.Value.Content, writable: false);
            var save = await _mediaStore.SaveAsync(
                tenantId.Value,
                post.WorkspaceId,
                assetId,
                content,
                generated.Value.MimeType,
                OrganicMediaStorageTier.Durable,
                cancellationToken);
            if (save.IsFailure)
            {
                return Result<OrganicPostDto>.Failure(save.Error);
            }

            durableKey = save.Value;
            var probed = await ProbeDurableAsync(durableKey, generated.Value.MimeType, cancellationToken);
            if (probed.IsFailure)
            {
                return Result<OrganicPostDto>.Failure(await DeleteOrKeepAsync(durableKey, probed.Error, cancellationToken));
            }

            if (probed.Value.DurationMilliseconds is null or <= 0)
            {
                return Result<OrganicPostDto>.Failure(
                    await DeleteOrKeepAsync(durableKey, SocialErrors.VideoGenerationFailed, cancellationToken));
            }

            var attach = post.ReplaceGeneratedVideo(
                durableKey,
                generated.Value.MimeType,
                probed.Value.Width,
                probed.Value.Height,
                probed.Value.DurationMilliseconds.Value,
                assetId);
            if (attach.IsFailure)
            {
                return Result<OrganicPostDto>.Failure(await DeleteOrKeepAsync(durableKey, attach.Error, cancellationToken));
            }

            await _postRepository.UpdateAsync(post, cancellationToken);
            await _unitOfWork.CommitAsync(cancellationToken);

            foreach (var oldKey in previousObjectKeys)
            {
                await TryDeleteAsync(oldKey, cancellationToken);
            }

            return Result<OrganicPostDto>.Success(OrganicPostMapping.ToDto(post, _mediaPublicUrlResolver));
        }
        catch
        {
            if (!string.IsNullOrWhiteSpace(durableKey))
            {
                await TryDeleteAsync(durableKey, cancellationToken);
            }

            throw;
        }
    }

    private async Task<Result<MediaProbeResult>> ProbeDurableAsync(
        string objectKey,
        string mimeType,
        CancellationToken cancellationToken)
    {
        var open = await _mediaStore.OpenReadAsync(objectKey, cancellationToken);
        if (open.IsFailure)
        {
            return Result<MediaProbeResult>.Failure(open.Error);
        }

        await using (open.Value)
        {
            return await _mediaProbe.ProbeAsync(open.Value, mimeType, cancellationToken);
        }
    }

    private async Task<Error> DeleteOrKeepAsync(string objectKey, Error original, CancellationToken cancellationToken)
    {
        var delete = await _mediaStore.DeleteAsync(objectKey, cancellationToken);
        if (delete.IsFailure)
        {
            return original.Code.StartsWith("Storage.", StringComparison.Ordinal)
                ? original
                : SocialErrors.VideoGenerationFailed;
        }

        return original;
    }

    private async Task<Result<(byte[]? Bytes, string? Mime)>> LoadLogoAsync(
        Domain.Brand.BrandVoiceProfile brandVoice,
        CancellationToken cancellationToken)
    {
        if (!brandVoice.HasLogo)
        {
            return Result<(byte[]? Bytes, string? Mime)>.Success((null, null));
        }

        var openLogo = await _brandLogoStore.OpenReadAsync(brandVoice.LogoObjectKey!, cancellationToken);
        if (openLogo.IsFailure)
        {
            return Result<(byte[]? Bytes, string? Mime)>.Failure(SocialErrors.BrandLogoUnavailable);
        }

        await using (openLogo.Value)
        {
            using var buffer = new MemoryStream();
            await openLogo.Value.CopyToAsync(buffer, cancellationToken);
            return Result<(byte[]? Bytes, string? Mime)>.Success((buffer.ToArray(), brandVoice.LogoContentType));
        }
    }

    private async Task TryDeleteAsync(string objectKey, CancellationToken cancellationToken)
    {
        var delete = await _mediaStore.DeleteAsync(objectKey, cancellationToken);
        _ = delete;
    }
}
