using Agents.Application.Paid;
using Agents.Domain;
using Agents.Domain.Paid;
using Analytics.Domain.Creatives;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Domain.Posts;

namespace WebApi.AgentsRuns;

/// <summary>
/// Resolve criativo orgânico aprovado com mídia ou ativo do Creative Hub no host.
/// </summary>
public sealed class HostPaidCreativeResolver : IPaidCreativeResolver
{
    private readonly IOrganicPostRepository _posts;
    private readonly ICreativeHubAssetRepository _hub;

    /// <summary>
    /// Inicializa o resolvedor com os repositórios do host.
    /// </summary>
    /// <param name="posts">Posts orgânicos do schema social.</param>
    /// <param name="hub">Ativos do Creative Hub.</param>
    public HostPaidCreativeResolver(IOrganicPostRepository posts, ICreativeHubAssetRepository hub)
    {
        _posts = posts ?? throw new ArgumentNullException(nameof(posts));
        _hub = hub ?? throw new ArgumentNullException(nameof(hub));
    }

    /// <inheritdoc />
    public async Task<Result> ResolveAsync(
        Guid workspaceId,
        PaidCreativeReference creative,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (creative.Kind == PaidCreativeKind.OrganicPost)
        {
            var post = await _posts.GetByIdAsync(creative.Id, cancellationToken);
            if (post is null
                || post.WorkspaceId != workspaceId
                || post.Status != OrganicPostStatus.Approved
                || post.Media.Count == 0)
            {
                return Result.Failure(PaidErrors.PlanInvalid);
            }

            return Result.Success();
        }

        var asset = await _hub.GetByIdAsync(creative.Id, cancellationToken);
        if (asset is null || asset.WorkspaceId != workspaceId)
        {
            return Result.Failure(PaidErrors.PlanInvalid);
        }

        return Result.Success();
    }
}
