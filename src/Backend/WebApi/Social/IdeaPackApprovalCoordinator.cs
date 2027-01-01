using Agents.Application.Abstractions;
using Agents.Application.Handoffs.Commands.OpenIdeaPackMediaHandoffs;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Ideation;
using SocialPublishing.Application.Ideation.Commands.DecideIdeaPackByAgency;
using SocialPublishing.Application.Ideation.Commands.DecidePublicIdeaPack;
using SocialPublishing.Application.Ideation.Commands.AcceptMaterializedIdea;
using SocialPublishing.Application.Ideation.Commands.MaterializeIdeaPack;
using SocialPublishing.Application.Ideation.Commands.MaterializeIdeaPackByAgency;
using SocialPublishing.Application.Ideation.DTOs;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Domain.Posts;

namespace WebApi.Social;

/// <summary>
/// Após a aprovação do pacote, grava handoffs de mídia e materializa rascunhos.
/// </summary>
public sealed class IdeaPackApprovalCoordinator
{
    private readonly ICommandBus _sender;
    private readonly IContentIdeaPackRepository _packs;
    private readonly IAgentProposalRepository _proposals;

    /// <summary>
    /// Inicializa o coordenador.
    /// </summary>
    /// <param name="sender">Barramento in-process.</param>
    /// <param name="packs">Repositório dos pacotes.</param>
    /// <param name="proposals">Propostas da corrida de ideação.</param>
    public IdeaPackApprovalCoordinator(
        ICommandBus sender,
        IContentIdeaPackRepository packs,
        IAgentProposalRepository proposals)
    {
        _sender = sender ?? throw new ArgumentNullException(nameof(sender));
        _packs = packs ?? throw new ArgumentNullException(nameof(packs));
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
    }

    /// <summary>
    /// Decide pelo portal e, se aprovado, abre handoff e materializa.
    /// </summary>
    /// <param name="token">Token opaco do portal.</param>
    /// <param name="packId">Pacote alvo.</param>
    /// <param name="decision">Aprovar, recusar ou pedir ajuste.</param>
    /// <param name="comment">Comentário obrigatório em recusa e ajuste.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Status do pacote após a decisão.</returns>
    public async Task<Result<IdeaPackMutationDto>> DecidePublicAsync(
        string token,
        Guid packId,
        IdeaPackDecision decision,
        string? comment,
        CancellationToken cancellationToken)
    {
        var decided = await _sender.SendAsync(
            new DecidePublicIdeaPackCommand(token, packId, decision, comment),
            cancellationToken);
        if (decided.IsFailure)
        {
            return decided;
        }

        if (decided.Value.Status == ContentIdeaPackStatus.Approved)
        {
            await AfterApprovedAsync(packId, cancellationToken);
        }

        return decided;
    }

    /// <summary>
    /// Decide pela agência e, se aprovado, abre handoff e materializa.
    /// </summary>
    /// <param name="workspaceId">Workspace dono.</param>
    /// <param name="packId">Pacote alvo.</param>
    /// <param name="decision">Aprovar, recusar ou pedir ajuste.</param>
    /// <param name="comment">Comentário obrigatório em recusa e ajuste.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Status do pacote após a decisão.</returns>
    public async Task<Result<IdeaPackMutationDto>> DecideAgencyAsync(
        Guid workspaceId,
        Guid packId,
        IdeaPackDecision decision,
        string? comment,
        CancellationToken cancellationToken)
    {
        var decided = await _sender.SendAsync(
            new DecideIdeaPackByAgencyCommand(workspaceId, packId, decision, comment),
            cancellationToken);
        if (decided.IsFailure)
        {
            return decided;
        }

        if (decided.Value.Status == ContentIdeaPackStatus.Approved)
        {
            await AfterApprovedAsync(packId, cancellationToken);
        }

        return decided;
    }

    /// <summary>
    /// Materializa o pacote aprovado. Usado no retry autenticado.
    /// </summary>
    /// <param name="workspaceId">Workspace dono.</param>
    /// <param name="packId">Pacote aprovado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Posts criados e slots falhos.</returns>
    public async Task<Result<MaterializedIdeaPackDto>> MaterializeAsync(
        Guid workspaceId,
        Guid packId,
        CancellationToken cancellationToken)
    {
        var materialized = await _sender.SendAsync(
            new MaterializeIdeaPackByAgencyCommand(workspaceId, packId),
            cancellationToken);
        if (materialized.IsSuccess)
        {
            await AcceptCreatedPostsAsync(workspaceId, materialized.Value.CreatedPostIds, cancellationToken);
        }

        return materialized;
    }

    private async Task AfterApprovedAsync(Guid packId, CancellationToken cancellationToken)
    {
        var pack = await _packs.GetByIdAsync(packId, cancellationToken);
        if (pack is null)
        {
            return;
        }

        var proposal = await _proposals.GetByRunIdAsync(pack.RunId, cancellationToken);
        var sourceId = proposal?.Id ?? pack.Id;
        var active = pack.ActiveIdeas;
        var includeImage = active.Any(idea =>
            idea.Format is OrganicPostFormat.FeedImage or OrganicPostFormat.FeedCarousel or OrganicPostFormat.StoryImage);
        var includeVideo = active.Any(idea =>
            idea.Format is OrganicPostFormat.Reel or OrganicPostFormat.TikTokVideo or OrganicPostFormat.StoryVideo);

        await _sender.SendAsync(
            new OpenIdeaPackMediaHandoffsCommand(pack.WorkspaceId, sourceId, includeImage, includeVideo),
            cancellationToken);

        var materialized = await _sender.SendAsync(
            new MaterializeIdeaPackCommand(pack.WorkspaceId, pack.Id),
            cancellationToken);
        if (materialized.IsSuccess)
        {
            await AcceptCreatedPostsAsync(pack.WorkspaceId, materialized.Value.CreatedPostIds, cancellationToken);
        }
    }

    private async Task AcceptCreatedPostsAsync(
        Guid workspaceId,
        IReadOnlyList<Guid> postIds,
        CancellationToken cancellationToken)
    {
        foreach (var postId in postIds)
        {
            await _sender.SendAsync(new AcceptMaterializedIdeaCommand(workspaceId, postId), cancellationToken);
        }
    }
}
