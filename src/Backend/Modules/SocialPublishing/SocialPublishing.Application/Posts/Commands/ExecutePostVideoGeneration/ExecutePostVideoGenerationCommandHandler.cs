using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Posts.Commands.GeneratePostVideo;
using SocialPublishing.Application.Posts.DTOs;
using SocialPublishing.Domain;

namespace SocialPublishing.Application.Posts.Commands.ExecutePostVideoGeneration;

/// <summary>
/// Executa a geração de vídeo da corrida <c>VideoGeneration</c> sem RBAC de usuário.
/// </summary>
public sealed class ExecutePostVideoGenerationCommandHandler
    : ICommandHandler<ExecutePostVideoGenerationCommand, OrganicPostDto>
{
    private readonly ITenantContextAccessor _tenantContextAccessor;
    private readonly GeneratePostVideoCommandHandler _generation;

    /// <summary>
    /// Inicializa o handler da corrida com as mesmas portas da geração de vídeo.
    /// </summary>
    /// <param name="postRepository">Repositório de posts.</param>
    /// <param name="brandVoiceRepository">Repositório do Brand Voice.</param>
    /// <param name="videoGenerator">Porta do provedor de vídeo.</param>
    /// <param name="mediaProbe">Sonda de dimensões e duração.</param>
    /// <param name="brandLogoStore">Leitura do logo da marca.</param>
    /// <param name="mediaStore">Armazenamento orgânico.</param>
    /// <param name="mediaPublicUrlResolver">URL pública da mídia.</param>
    /// <param name="unitOfWork">Commit do schema social.</param>
    /// <param name="tenantContextAccessor">Tenant restaurado pelo consumidor.</param>
    /// <param name="currentUserContext">Contexto de usuário; a corrida não exige autenticação.</param>
    /// <param name="packs">Repositório dos pacotes de ideia.</param>
    public ExecutePostVideoGenerationCommandHandler(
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
        _tenantContextAccessor = tenantContextAccessor ?? throw new ArgumentNullException(nameof(tenantContextAccessor));
        _generation = new GeneratePostVideoCommandHandler(
            postRepository,
            brandVoiceRepository,
            videoGenerator,
            mediaProbe,
            brandLogoStore,
            mediaStore,
            mediaPublicUrlResolver,
            unitOfWork,
            tenantContextAccessor,
            currentUserContext,
            packs);
    }

    /// <inheritdoc />
    public async Task<Result<OrganicPostDto>> Handle(
        ExecutePostVideoGenerationCommand request,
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
