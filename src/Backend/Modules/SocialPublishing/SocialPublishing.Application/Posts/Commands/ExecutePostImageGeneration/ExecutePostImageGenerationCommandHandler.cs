using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Primitives;
using Microsoft.Extensions.Options;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Options;
using SocialPublishing.Application.Posts.Commands.GeneratePostImage;
using SocialPublishing.Application.Posts.DTOs;
using SocialPublishing.Domain;

namespace SocialPublishing.Application.Posts.Commands.ExecutePostImageGeneration;

/// <summary>
/// Executa a geração de imagem da corrida <c>ImageGeneration</c> sem RBAC de usuário.
/// </summary>
public sealed class ExecutePostImageGenerationCommandHandler
    : ICommandHandler<ExecutePostImageGenerationCommand, OrganicPostDto>
{
    private readonly ITenantContextAccessor _tenantContextAccessor;
    private readonly GeneratePostImageCommandHandler _generation;

    /// <summary>
    /// Inicializa o handler da corrida com as mesmas portas da geração de feed.
    /// </summary>
    /// <param name="postRepository">Repositório de posts.</param>
    /// <param name="brandVoiceRepository">Repositório do Brand Voice.</param>
    /// <param name="imageGenerator">Porta do provedor de imagem.</param>
    /// <param name="feedImageNormalizer">Normalizador de PNG gerado.</param>
    /// <param name="brandLogoStore">Leitura do logo da marca.</param>
    /// <param name="mediaStore">Armazenamento orgânico.</param>
    /// <param name="mediaPublicUrlResolver">URL pública da mídia.</param>
    /// <param name="unitOfWork">Commit do schema social.</param>
    /// <param name="tenantContextAccessor">Tenant restaurado pelo consumidor.</param>
    /// <param name="currentUserContext">Contexto de usuário; a corrida não exige autenticação.</param>
    /// <param name="imageAiOptions">Configuração <c>SocialImageAi</c>.</param>
    /// <param name="packs">Repositório dos pacotes de ideia.</param>
    /// <param name="checkpoints">Checkpoint de slide do carrossel.</param>
    public ExecutePostImageGenerationCommandHandler(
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
        _tenantContextAccessor = tenantContextAccessor ?? throw new ArgumentNullException(nameof(tenantContextAccessor));
        _generation = new GeneratePostImageCommandHandler(
            postRepository,
            brandVoiceRepository,
            imageGenerator,
            feedImageNormalizer,
            brandLogoStore,
            mediaStore,
            mediaPublicUrlResolver,
            unitOfWork,
            tenantContextAccessor,
            currentUserContext,
            imageAiOptions,
            packs,
            checkpoints);
    }

    /// <inheritdoc />
    public async Task<Result<OrganicPostDto>> Handle(
        ExecutePostImageGenerationCommand request,
        CancellationToken cancellationToken)
    {
        if (_tenantContextAccessor.TenantContext is null)
        {
            return Result<OrganicPostDto>.Failure(SocialErrors.TenantRequired);
        }

        return await _generation.ExecuteWithoutUserAsync(
            request.WorkspaceId,
            request.PostId,
            cancellationToken);
    }
}
