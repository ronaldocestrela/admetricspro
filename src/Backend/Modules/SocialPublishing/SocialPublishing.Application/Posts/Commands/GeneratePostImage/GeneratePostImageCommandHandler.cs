using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Primitives;
using Microsoft.Extensions.Options;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Options;
using SocialPublishing.Application.Planning.Images;
using SocialPublishing.Application.Posts.DTOs;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Posts;

namespace SocialPublishing.Application.Posts.Commands.GeneratePostImage;

/// <summary>
/// Orquestra geração de imagem IA, persistência no armazenamento orgânico e anexação ao post aprovado.
/// </summary>
public sealed class GeneratePostImageCommandHandler
    : ICommandHandler<GeneratePostImageCommand, OrganicPostDto>
{
    private const int MaxDirectionLength = 500;

    private readonly IOrganicPostRepository _postRepository;
    private readonly IBrandVoiceRepository _brandVoiceRepository;
    private readonly ISocialImageGenerator _imageGenerator;
    private readonly IGeneratedFeedImageNormalizer _feedImageNormalizer;
    private readonly IBrandLogoStore _brandLogoStore;
    private readonly IOrganicMediaStore _mediaStore;
    private readonly IOrganicMediaPublicUrlResolver _mediaPublicUrlResolver;
    private readonly ISocialPublishingUnitOfWork _unitOfWork;
    private readonly ITenantContextAccessor _tenantContextAccessor;
    private readonly ICurrentUserContext _currentUserContext;
    private readonly SocialImageAiOptions _imageAiOptions;
    private readonly IContentIdeaPackRepository _packs;
    private readonly IGeneratedCarouselSlideCheckpointRepository _checkpoints;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="GeneratePostImageCommandHandler"/>.
    /// </summary>
    /// <param name="postRepository">Repositório de posts.</param>
    /// <param name="brandVoiceRepository">Repositório do Brand Voice.</param>
    /// <param name="imageGenerator">Porta do provedor de imagem.</param>
    /// <param name="feedImageNormalizer">Normalizador de PNG gerado.</param>
    /// <param name="brandLogoStore">Leitura do logo da marca.</param>
    /// <param name="mediaStore">Armazenamento orgânico.</param>
    /// <param name="mediaPublicUrlResolver">URL pública da mídia.</param>
    /// <param name="unitOfWork">Commit do schema social.</param>
    /// <param name="tenantContextAccessor">Tenant da requisição.</param>
    /// <param name="currentUserContext">Usuário autenticado no feed legado.</param>
    /// <param name="imageAiOptions">Configuração <c>SocialImageAi</c>.</param>
    /// <param name="packs">Repositório dos pacotes de ideia.</param>
    /// <param name="checkpoints">Checkpoint de slide do carrossel.</param>
    public GeneratePostImageCommandHandler(
        IOrganicPostRepository postRepository,
        IBrandVoiceRepository brandVoiceRepository,
        ISocialImageGenerator imageGenerator,
        IGeneratedFeedImageNormalizer feedImageNormalizer,
        IBrandLogoStore brandLogoStore,
        IOrganicMediaStore mediaStore,
        IOrganicMediaPublicUrlResolver mediaPublicUrlResolver,
        ISocialPublishingUnitOfWork unitOfWork,
        ITenantContextAccessor tenantContextAccessor,
        ICurrentUserContext currentUserContext,
        IOptions<SocialImageAiOptions> imageAiOptions,
        IContentIdeaPackRepository packs,
        IGeneratedCarouselSlideCheckpointRepository checkpoints)
    {
        _postRepository = postRepository ?? throw new ArgumentNullException(nameof(postRepository));
        _brandVoiceRepository = brandVoiceRepository ?? throw new ArgumentNullException(nameof(brandVoiceRepository));
        _imageGenerator = imageGenerator ?? throw new ArgumentNullException(nameof(imageGenerator));
        _feedImageNormalizer = feedImageNormalizer ?? throw new ArgumentNullException(nameof(feedImageNormalizer));
        _brandLogoStore = brandLogoStore ?? throw new ArgumentNullException(nameof(brandLogoStore));
        _mediaStore = mediaStore ?? throw new ArgumentNullException(nameof(mediaStore));
        _mediaPublicUrlResolver = mediaPublicUrlResolver ?? throw new ArgumentNullException(nameof(mediaPublicUrlResolver));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _tenantContextAccessor = tenantContextAccessor ?? throw new ArgumentNullException(nameof(tenantContextAccessor));
        _currentUserContext = currentUserContext ?? throw new ArgumentNullException(nameof(currentUserContext));
        _imageAiOptions = imageAiOptions?.Value ?? throw new ArgumentNullException(nameof(imageAiOptions));
        _packs = packs ?? throw new ArgumentNullException(nameof(packs));
        _checkpoints = checkpoints ?? throw new ArgumentNullException(nameof(checkpoints));
    }

    /// <inheritdoc />
    public async Task<Result<OrganicPostDto>> Handle(GeneratePostImageCommand request, CancellationToken cancellationToken)
    {
        if (request.Direction is { Length: > MaxDirectionLength })
        {
            return Result<OrganicPostDto>.Failure(SocialErrors.ImageGenerationDirectionTooLong);
        }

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

        return await GenerateAsync(loadResult.Value, request.Direction?.Trim(), cancellationToken);
    }

    /// <summary>
    /// Gera a mídia do post já carregado, sem RBAC de usuário. Usado pela corrida <c>ImageGeneration</c>.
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

        return await GenerateAsync(post, direction: null, cancellationToken);
    }

    private async Task<Result<OrganicPostDto>> GenerateAsync(
        OrganicPost post,
        string? direction,
        CancellationToken cancellationToken)
    {
        if (post.Status != OrganicPostStatus.Approved)
        {
            return Result<OrganicPostDto>.Failure(
                post.IdeaId is not null ? SocialErrors.IdeaNotApproved : SocialErrors.InvalidTransition);
        }

        if (post.Format is not (OrganicPostFormat.FeedImage or OrganicPostFormat.StoryImage or OrganicPostFormat.FeedCarousel))
        {
            return Result<OrganicPostDto>.Failure(SocialErrors.ImageGenerationFormatUnsupported);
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

            direction = null;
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

        var briefs = ImageBriefBuilder.BuildMany(
            brandVoice,
            post,
            _imageAiOptions.ImageSize,
            idea,
            direction,
            logo.Value.Bytes,
            logo.Value.Mime);
        if (briefs.IsFailure)
        {
            return Result<OrganicPostDto>.Failure(briefs.Error);
        }

        var tenantId = _tenantContextAccessor.TenantContext!.TenantId;
        if (tenantId is null || tenantId == Guid.Empty)
        {
            return Result<OrganicPostDto>.Failure(SocialErrors.TenantRequired);
        }

        if (post.Format == OrganicPostFormat.FeedCarousel)
        {
            return await GenerateCarouselAsync(post, briefs.Value, tenantId.Value, cancellationToken);
        }

        return await GenerateSingleAsync(post, briefs.Value[0], tenantId.Value, cancellationToken);
    }

    private async Task<Result<OrganicPostDto>> GenerateSingleAsync(
        OrganicPost post,
        ImageBrief brief,
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        var generated = await GenerateNormalizedAsync(brief, cancellationToken);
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
            var save = await SaveDurableAsync(tenantId, post.WorkspaceId, assetId, generated.Value, cancellationToken);
            if (save.IsFailure)
            {
                return Result<OrganicPostDto>.Failure(save.Error);
            }

            durableKey = save.Value;
            var attach = post.ReplaceGeneratedImage(
                durableKey,
                generated.Value.MimeType,
                generated.Value.Width,
                generated.Value.Height,
                assetId);
            if (attach.IsFailure)
            {
                await TryDeleteAsync(durableKey, cancellationToken);
                return Result<OrganicPostDto>.Failure(attach.Error);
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

    private async Task<Result<OrganicPostDto>> GenerateCarouselAsync(
        OrganicPost post,
        IReadOnlyList<ImageBrief> briefs,
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        var existing = await _checkpoints.ListByPostIdAsync(post.Id, cancellationToken);
        var byIndex = existing.ToDictionary(item => item.SlideIndex);
        var slides = new List<GeneratedCarouselSlide>(briefs.Count);

        for (var index = 0; index < briefs.Count; index++)
        {
            if (byIndex.TryGetValue(index, out var checkpoint))
            {
                slides.Add(new GeneratedCarouselSlide(
                    checkpoint.ObjectKey,
                    checkpoint.MimeType,
                    checkpoint.Width,
                    checkpoint.Height,
                    checkpoint.AssetId));
                continue;
            }

            var generated = await GenerateNormalizedAsync(briefs[index], cancellationToken);
            if (generated.IsFailure)
            {
                return Result<OrganicPostDto>.Failure(generated.Error);
            }

            var assetId = Guid.NewGuid();
            var save = await SaveDurableAsync(tenantId, post.WorkspaceId, assetId, generated.Value, cancellationToken);
            if (save.IsFailure)
            {
                return Result<OrganicPostDto>.Failure(save.Error);
            }

            var created = GeneratedCarouselSlideCheckpoint.Create(
                post.Id,
                index,
                assetId,
                save.Value,
                generated.Value.MimeType,
                generated.Value.Width,
                generated.Value.Height);
            await _checkpoints.UpsertAsync(created, cancellationToken);
            await _unitOfWork.CommitAsync(cancellationToken);
            slides.Add(new GeneratedCarouselSlide(
                save.Value,
                generated.Value.MimeType,
                generated.Value.Width,
                generated.Value.Height,
                assetId));
        }

        var previousObjectKeys = post.Media
            .Select(m => m.ObjectKey)
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Select(k => k!)
            .ToList();

        var attach = post.ReplaceGeneratedCarousel(slides);
        if (attach.IsFailure)
        {
            return Result<OrganicPostDto>.Failure(attach.Error);
        }

        await _postRepository.UpdateAsync(post, cancellationToken);
        await _checkpoints.DeleteByPostIdAsync(post.Id, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);

        foreach (var oldKey in previousObjectKeys)
        {
            await TryDeleteAsync(oldKey, cancellationToken);
        }

        return Result<OrganicPostDto>.Success(OrganicPostMapping.ToDto(post, _mediaPublicUrlResolver));
    }

    private async Task<Result<NormalizedFeedImage>> GenerateNormalizedAsync(
        ImageBrief brief,
        CancellationToken cancellationToken)
    {
        var generated = await _imageGenerator.GenerateAsync(brief, cancellationToken);
        if (generated.IsFailure)
        {
            return Result<NormalizedFeedImage>.Failure(generated.Error);
        }

        return await _feedImageNormalizer.NormalizeAsync(
            generated.Value.Content,
            generated.Value.MimeType,
            brief.AspectRatio,
            cancellationToken);
    }

    private async Task<Result<string>> SaveDurableAsync(
        Guid tenantId,
        Guid workspaceId,
        Guid assetId,
        NormalizedFeedImage image,
        CancellationToken cancellationToken)
    {
        await using var content = new MemoryStream(image.Content, writable: false);
        return await _mediaStore.SaveAsync(
            tenantId,
            workspaceId,
            assetId,
            content,
            image.MimeType,
            OrganicMediaStorageTier.Durable,
            cancellationToken);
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
