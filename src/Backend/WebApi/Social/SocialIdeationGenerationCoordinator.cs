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
using SocialPublishing.Application.Ideation.Commands.AcceptIdeaPackGeneration;
using SocialPublishing.Application.Ideation.Commands.BindIdeaPackGenerationRun;
using SocialPublishing.Application.Ideation.DTOs;
using SocialPublishing.Domain;
using Tenants.Application.Rbac.Models;
using Tenants.Application.Rbac.Services;

namespace WebApi.Social;

/// <summary>
/// Orquestra o POST de ideação: permissão, flag, estratégia vigente, pedido social e enqueue da corrida.
/// </summary>
public sealed class SocialIdeationGenerationCoordinator
{
    private readonly ICommandBus _bus;
    private readonly ISocialIdeationInputAssembler _assembler;
    private readonly IAgentsFeaturePolicy _features;
    private readonly IAgentRunEnqueueService _enqueue;
    private readonly ITenantContextAccessor _tenants;
    private readonly IContentIdeaPackRepository _packs;
    private readonly ICurrentUserContext _currentUser;
    private readonly IPermissionEvaluator _permissions;

    /// <summary>
    /// Inicializa o coordenador.
    /// </summary>
    /// <param name="bus">Barramento in-process.</param>
    /// <param name="assembler">Leitura da estratégia vigente.</param>
    /// <param name="features">Flags do estúdio e do kind.</param>
    /// <param name="enqueue">Enqueue da corrida, sem exigir <c>agents.runs.write</c>.</param>
    /// <param name="tenants">Tenant da requisição.</param>
    /// <param name="packs">Pacotes, para devolver packId quando a corrida conclui no processo.</param>
    /// <param name="currentUser">Usuário autenticado da requisição.</param>
    /// <param name="permissions">Avaliador RBAC do tenant.</param>
    public SocialIdeationGenerationCoordinator(
        ICommandBus bus,
        ISocialIdeationInputAssembler assembler,
        IAgentsFeaturePolicy features,
        IAgentRunEnqueueService enqueue,
        ITenantContextAccessor tenants,
        IContentIdeaPackRepository packs,
        ICurrentUserContext currentUser,
        IPermissionEvaluator permissions)
    {
        _bus = bus ?? throw new ArgumentNullException(nameof(bus));
        _assembler = assembler ?? throw new ArgumentNullException(nameof(assembler));
        _features = features ?? throw new ArgumentNullException(nameof(features));
        _enqueue = enqueue ?? throw new ArgumentNullException(nameof(enqueue));
        _tenants = tenants ?? throw new ArgumentNullException(nameof(tenants));
        _packs = packs ?? throw new ArgumentNullException(nameof(packs));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
        _permissions = permissions ?? throw new ArgumentNullException(nameof(permissions));
    }

    /// <summary>
    /// Aceita o pedido e enfileira <see cref="AgentKind.SocialIdeation"/>.
    /// </summary>
    /// <param name="workspaceId">Workspace dono.</param>
    /// <param name="rangeStart">Início inclusivo.</param>
    /// <param name="rangeEnd">Fim inclusivo.</param>
    /// <param name="timeZoneId">Fuso IANA.</param>
    /// <param name="postsPerWeek">Teto semanal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Snapshot da corrida ou falha de negócio.</returns>
    public async Task<Result<IdeaPackGenerationAcceptedDto>> GenerateAsync(
        Guid workspaceId,
        DateOnly rangeStart,
        DateOnly rangeEnd,
        string timeZoneId,
        int postsPerWeek,
        CancellationToken cancellationToken = default)
    {
        var tenantId = _tenants.TenantContext?.TenantId;
        if (tenantId is null || tenantId.Value == Guid.Empty)
        {
            return Result<IdeaPackGenerationAcceptedDto>.Failure(SocialErrors.TenantRequired);
        }

        var userId = _currentUser.UserId;
        if (!userId.HasValue || userId.Value == Guid.Empty)
        {
            return Result<IdeaPackGenerationAcceptedDto>.Failure(
                Error.Unauthorized("Auth.Unauthorized", "Operação requer autenticação de usuário no inquilino."));
        }

        var permission = await _permissions.HasPermissionAsync(
            userId.Value,
            TenantPermission.SocialCopilotGenerate,
            new PermissionContext(WorkspaceId: workspaceId),
            cancellationToken);
        if (permission.IsFailure)
        {
            return Result<IdeaPackGenerationAcceptedDto>.Failure(permission.Error);
        }

        if (!permission.Value)
        {
            return Result<IdeaPackGenerationAcceptedDto>.Failure(
                Error.Forbidden("Auth.Forbidden", $"Usuário não possui a permissão requerida: {TenantPermission.SocialCopilotGenerate}."));
        }

        if (!await _features.IsRunEnabledAsync(tenantId.Value, AgentKind.SocialIdeation, cancellationToken))
        {
            return Result<IdeaPackGenerationAcceptedDto>.Failure(AgentsErrors.AgentDisabled);
        }

        var strategy = await _assembler.GetCurrentStrategyProposalIdAsync(workspaceId, cancellationToken);
        if (strategy.IsFailure)
        {
            return Result<IdeaPackGenerationAcceptedDto>.Failure(strategy.Error);
        }

        var accepted = await _bus.SendAsync(
            new AcceptIdeaPackGenerationCommand(
                workspaceId,
                rangeStart,
                rangeEnd,
                timeZoneId,
                postsPerWeek,
                strategy.Value),
            cancellationToken);
        if (accepted.IsFailure)
        {
            return Result<IdeaPackGenerationAcceptedDto>.Failure(accepted.Error);
        }

        var ceilings = await _bus.QueryAsync(new GetTenantAgentUsageCeilingsQuery(tenantId.Value), cancellationToken);
        if (ceilings.IsFailure)
        {
            return Result<IdeaPackGenerationAcceptedDto>.Failure(ceilings.Error);
        }

        var enqueued = await _enqueue.EnqueueAsync(
            new EnqueueAgentRunCommand(
                workspaceId,
                AgentKind.SocialIdeation,
                accepted.Value.GenerationId.ToString("N"),
                Guid.NewGuid(),
                ceilings.Value.MonthlyLanguageTokens,
                ceilings.Value.MonthlyImages,
                ceilings.Value.MonthlyVideoSeconds,
                ceilings.Value.MonthlySiteCrawls),
            cancellationToken);
        if (enqueued.IsFailure)
        {
            return Result<IdeaPackGenerationAcceptedDto>.Failure(enqueued.Error);
        }

        var bound = await _bus.SendAsync(
            new BindIdeaPackGenerationRunCommand(accepted.Value.GenerationId, enqueued.Value.RunId),
            cancellationToken);
        if (bound.IsFailure)
        {
            return Result<IdeaPackGenerationAcceptedDto>.Failure(bound.Error);
        }

        var pack = await _packs.GetByRunIdAsync(enqueued.Value.RunId, cancellationToken);
        return Result<IdeaPackGenerationAcceptedDto>.Success(
            new IdeaPackGenerationAcceptedDto(
                enqueued.Value.RunId,
                enqueued.Value.Status.ToString(),
                enqueued.Value.Attempt,
                pack?.Id));
    }
}
