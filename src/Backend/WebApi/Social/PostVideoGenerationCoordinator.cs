using Agents.Application.Abstractions;
using Agents.Application.Runs.Commands.EnqueueAgentRun;
using Agents.Domain;
using Agents.Domain.Runs;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Application.Tenants.Queries.GetTenantAgentUsageCeilings;
using BuildingBlocks.Domain.Primitives;
using BuildingBlocks.Domain.Tenants;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Posts.DTOs;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Posts;
using Tenants.Application.Rbac.Models;
using Tenants.Application.Rbac.Services;

namespace WebApi.Social;

/// <summary>
/// Orquestra o POST de vídeo: permissão, flag, cota de 15 segundos e enqueue da corrida.
/// </summary>
public sealed class PostVideoGenerationCoordinator
{
    private readonly ICommandBus _bus;
    private readonly IOrganicPostRepository _posts;
    private readonly IContentIdeaPackRepository _packs;
    private readonly IAgentsFeaturePolicy _features;
    private readonly IAgentRunEnqueueService _enqueue;
    private readonly IAgentRunRepository _runs;
    private readonly ITenantContextAccessor _tenants;
    private readonly ICurrentUserContext _currentUser;
    private readonly IPermissionEvaluator _permissions;

    /// <summary>
    /// Inicializa o coordenador.
    /// </summary>
    /// <param name="bus">Barramento in-process.</param>
    /// <param name="posts">Repositório dos posts.</param>
    /// <param name="packs">Repositório dos pacotes.</param>
    /// <param name="features">Flags do estúdio e do kind.</param>
    /// <param name="enqueue">Enqueue da corrida, sem exigir <c>agents.runs.write</c>.</param>
    /// <param name="runs">Corridas existentes, para o sufixo de tentativa após sucesso.</param>
    /// <param name="tenants">Tenant da requisição.</param>
    /// <param name="currentUser">Usuário autenticado da requisição.</param>
    /// <param name="permissions">Avaliador RBAC do tenant.</param>
    public PostVideoGenerationCoordinator(
        ICommandBus bus,
        IOrganicPostRepository posts,
        IContentIdeaPackRepository packs,
        IAgentsFeaturePolicy features,
        IAgentRunEnqueueService enqueue,
        IAgentRunRepository runs,
        ITenantContextAccessor tenants,
        ICurrentUserContext currentUser,
        IPermissionEvaluator permissions)
    {
        _bus = bus ?? throw new ArgumentNullException(nameof(bus));
        _posts = posts ?? throw new ArgumentNullException(nameof(posts));
        _packs = packs ?? throw new ArgumentNullException(nameof(packs));
        _features = features ?? throw new ArgumentNullException(nameof(features));
        _enqueue = enqueue ?? throw new ArgumentNullException(nameof(enqueue));
        _runs = runs ?? throw new ArgumentNullException(nameof(runs));
        _tenants = tenants ?? throw new ArgumentNullException(nameof(tenants));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
        _permissions = permissions ?? throw new ArgumentNullException(nameof(permissions));
    }

    /// <summary>
    /// Indica se o formato usa a corrida <see cref="AgentKind.VideoGeneration"/>.
    /// </summary>
    /// <param name="format">Formato do post.</param>
    /// <returns><c>true</c> para Reel, TikTok e Story em vídeo.</returns>
    public static bool UsesAgentRun(OrganicPostFormat format) =>
        format is OrganicPostFormat.Reel or OrganicPostFormat.TikTokVideo or OrganicPostFormat.StoryVideo;

    /// <summary>
    /// Carrega o post para decidir o contrato HTTP.
    /// </summary>
    /// <param name="workspaceId">Workspace dono.</param>
    /// <param name="postId">Post alvo.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O post ou falha de negócio.</returns>
    public async Task<Result<OrganicPost>> LoadPostAsync(
        Guid workspaceId,
        Guid postId,
        CancellationToken cancellationToken = default)
    {
        var post = await _posts.GetByIdAsync(postId, cancellationToken);
        if (post is null || post.WorkspaceId != workspaceId)
        {
            return Result<OrganicPost>.Failure(SocialErrors.PostNotFound);
        }

        return Result<OrganicPost>.Success(post);
    }

    /// <summary>
    /// Enfileira <see cref="AgentKind.VideoGeneration"/> para Reel, TikTok ou Story em vídeo.
    /// </summary>
    /// <param name="workspaceId">Workspace dono.</param>
    /// <param name="postId">Post aprovado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Snapshot da corrida ou falha de negócio.</returns>
    public async Task<Result<PostVideoGenerationAcceptedDto>> GenerateAsync(
        Guid workspaceId,
        Guid postId,
        CancellationToken cancellationToken = default)
    {
        var tenantId = _tenants.TenantContext?.TenantId;
        if (tenantId is null || tenantId.Value == Guid.Empty)
        {
            return Result<PostVideoGenerationAcceptedDto>.Failure(SocialErrors.TenantRequired);
        }

        var userId = _currentUser.UserId;
        if (!userId.HasValue || userId.Value == Guid.Empty)
        {
            return Result<PostVideoGenerationAcceptedDto>.Failure(
                Error.Unauthorized("Auth.Unauthorized", "Operação requer autenticação de usuário no inquilino."));
        }

        var permission = await _permissions.HasPermissionAsync(
            userId.Value,
            TenantPermission.SocialCopilotGenerate,
            new PermissionContext(WorkspaceId: workspaceId),
            cancellationToken);
        if (permission.IsFailure)
        {
            return Result<PostVideoGenerationAcceptedDto>.Failure(permission.Error);
        }

        if (!permission.Value)
        {
            return Result<PostVideoGenerationAcceptedDto>.Failure(
                Error.Forbidden("Auth.Forbidden", $"Usuário não possui a permissão requerida: {TenantPermission.SocialCopilotGenerate}."));
        }

        var loaded = await LoadPostAsync(workspaceId, postId, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<PostVideoGenerationAcceptedDto>.Failure(loaded.Error);
        }

        var post = loaded.Value;
        if (!UsesAgentRun(post.Format))
        {
            return Result<PostVideoGenerationAcceptedDto>.Failure(SocialErrors.VideoGenerationFormatUnsupported);
        }

        if (post.Status != OrganicPostStatus.Approved)
        {
            return Result<PostVideoGenerationAcceptedDto>.Failure(
                post.IdeaId is not null ? SocialErrors.IdeaNotApproved : SocialErrors.InvalidTransition);
        }

        if (post.IdeaId is Guid ideaId)
        {
            var pack = await _packs.GetByIdeaIdAsync(ideaId, cancellationToken);
            if (pack is null || pack.Status != ContentIdeaPackStatus.Approved)
            {
                return Result<PostVideoGenerationAcceptedDto>.Failure(SocialErrors.IdeaNotApproved);
            }

            var idea = pack.Ideas.FirstOrDefault(item => item.Id == ideaId && !item.Dropped);
            if (idea is null)
            {
                return Result<PostVideoGenerationAcceptedDto>.Failure(SocialErrors.IdeaNotApproved);
            }
        }

        if (!await _features.IsRunEnabledAsync(tenantId.Value, AgentKind.VideoGeneration, cancellationToken))
        {
            return Result<PostVideoGenerationAcceptedDto>.Failure(AgentsErrors.AgentDisabled);
        }

        var ceilings = await _bus.QueryAsync(new GetTenantAgentUsageCeilingsQuery(tenantId.Value), cancellationToken);
        if (ceilings.IsFailure)
        {
            return Result<PostVideoGenerationAcceptedDto>.Failure(ceilings.Error);
        }

        var inputHash = await ResolveInputHashAsync(workspaceId, post.Id, cancellationToken);
        var enqueued = await _enqueue.EnqueueAsync(
            new EnqueueAgentRunCommand(
                workspaceId,
                AgentKind.VideoGeneration,
                inputHash,
                Guid.NewGuid(),
                ceilings.Value.MonthlyLanguageTokens,
                ceilings.Value.MonthlyImages,
                ceilings.Value.MonthlyVideoSeconds,
                ceilings.Value.MonthlySiteCrawls),
            cancellationToken);
        if (enqueued.IsFailure)
        {
            return Result<PostVideoGenerationAcceptedDto>.Failure(enqueued.Error);
        }

        return Result<PostVideoGenerationAcceptedDto>.Success(
            new PostVideoGenerationAcceptedDto(
                enqueued.Value.RunId,
                enqueued.Value.Status.ToString(),
                enqueued.Value.Attempt,
                post.Id));
    }

    private async Task<string> ResolveInputHashAsync(
        Guid workspaceId,
        Guid postId,
        CancellationToken cancellationToken)
    {
        var baseHash = postId.ToString("N");
        var hash = baseHash;
        var generation = 1;
        while (true)
        {
            var key = AgentRunIdempotencyKey.Create(workspaceId, AgentKind.VideoGeneration, hash);
            if (key.IsFailure)
            {
                return hash;
            }

            var latest = await _runs.GetLatestByIdempotencyKeyAsync(
                workspaceId,
                AgentKind.VideoGeneration,
                key.Value,
                cancellationToken);
            if (latest is not { Status: AgentRunStatus.Succeeded })
            {
                return hash;
            }

            generation++;
            hash = $"{baseHash}r{generation}";
        }
    }
}
