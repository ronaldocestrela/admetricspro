using Microsoft.EntityFrameworkCore;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Application.Traction;
using SocialPublishing.Domain.Posts;

namespace SocialPublishing.Infrastructure.Persistence.Repositories;

/// <summary>
/// Implementação EF Core de <see cref="IOrganicPostRepository"/>.
/// </summary>
public sealed class OrganicPostRepository : IOrganicPostRepository
{
    private readonly SocialPublishingDbContextAccessor _contextAccessor;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="OrganicPostRepository"/>.
    /// </summary>
    /// <param name="contextAccessor">Acessor scoped do contexto social.</param>
    public OrganicPostRepository(SocialPublishingDbContextAccessor contextAccessor)
    {
        _contextAccessor = contextAccessor ?? throw new ArgumentNullException(nameof(contextAccessor));
    }

    /// <inheritdoc />
    public async Task<OrganicPost?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var contextResult = await _contextAccessor.GetDbContextAsync(cancellationToken);
        if (contextResult.IsFailure)
        {
            return null;
        }

        var post = await contextResult.Value.OrganicPosts
            .AsNoTracking()
            .Include("_media")
            .Include("_scheduleRevisions")
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
        post?.RestoreMediaOrder();
        return post;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<OrganicPost>> ListByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var contextResult = await _contextAccessor.GetDbContextAsync(cancellationToken);
        if (contextResult.IsFailure)
        {
            return Array.Empty<OrganicPost>();
        }

        var posts = await contextResult.Value.OrganicPosts
            .AsNoTracking()
            .Include("_media")
            .Where(p => p.WorkspaceId == workspaceId)
            .OrderBy(p => p.ScheduledAtUtc)
            .ToListAsync(cancellationToken);
        RestoreMediaOrder(posts);
        return posts;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<OrganicPost>> ListByWorkspaceScheduledRangeAsync(
        Guid workspaceId,
        DateTime fromUtc,
        DateTime toUtc,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var contextResult = await _contextAccessor.GetDbContextAsync(cancellationToken);
        if (contextResult.IsFailure)
        {
            return Array.Empty<OrganicPost>();
        }

        var posts = await contextResult.Value.OrganicPosts
            .AsNoTracking()
            .Include("_media")
            .Where(p => p.WorkspaceId == workspaceId &&
                        p.ScheduledAtUtc >= fromUtc &&
                        p.ScheduledAtUtc <= toUtc)
            .OrderBy(p => p.ScheduledAtUtc)
            .ToListAsync(cancellationToken);
        RestoreMediaOrder(posts);
        return posts;
    }

    /// <inheritdoc />
    public async Task AddAsync(OrganicPost post, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var contextResult = await _contextAccessor.GetDbContextAsync(cancellationToken);
        if (contextResult.IsFailure)
        {
            throw new InvalidOperationException(contextResult.Error.Code);
        }

        await contextResult.Value.OrganicPosts.AddAsync(post, cancellationToken);
    }

    /// <inheritdoc />
    public async Task UpdateAsync(OrganicPost post, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var contextResult = await _contextAccessor.GetDbContextAsync(cancellationToken);
        if (contextResult.IsFailure)
        {
            throw new InvalidOperationException(contextResult.Error.Code);
        }

        var context = contextResult.Value;

        var existingRevisionIds = (await context.OrganicPosts
                .AsNoTracking()
                .Include("_scheduleRevisions")
                .FirstOrDefaultAsync(p => p.Id == post.Id, cancellationToken))
            ?.ScheduleRevisions.Select(r => r.Id).ToHashSet()
            ?? [];

        var existingMediaIds = (await context.OrganicPosts
                .AsNoTracking()
                .Include("_media")
                .FirstOrDefaultAsync(p => p.Id == post.Id, cancellationToken))
            ?.Media.Select(m => m.Id).ToHashSet()
            ?? [];

        var trackedPost = context.ChangeTracker.Entries<OrganicPost>()
            .FirstOrDefault(e => e.Entity.Id == post.Id);

        if (trackedPost is not null && !ReferenceEquals(trackedPost.Entity, post))
        {
            trackedPost.State = EntityState.Detached;
        }

        if (trackedPost is null || !ReferenceEquals(trackedPost.Entity, post))
        {
            context.Attach(post);
        }

        context.Entry(post).State = EntityState.Modified;
        ApplyScheduleRevisionStates(context, post, existingRevisionIds);
        await ApplyMediaStatesAsync(context, post, existingMediaIds, cancellationToken);

        await Task.CompletedTask;
    }

    private static async Task ApplyMediaStatesAsync(
        DbContext context,
        OrganicPost post,
        IReadOnlySet<Guid> existingMediaIds,
        CancellationToken cancellationToken)
    {
        var currentIds = post.Media.Select(m => m.Id).ToHashSet();

        if (existingMediaIds.Count > 0)
        {
            var removedIds = existingMediaIds.Where(id => !currentIds.Contains(id)).ToList();
            if (removedIds.Count > 0)
            {
                var toRemove = await context.Set<OrganicMediaAsset>()
                    .Where(m => removedIds.Contains(m.Id))
                    .ToListAsync(cancellationToken);
                context.RemoveRange(toRemove);
            }
        }

        foreach (var media in post.Media)
        {
            var mediaEntry = context.Entry(media);
            if (!existingMediaIds.Contains(media.Id))
            {
                mediaEntry.Property("OrganicPostId").CurrentValue = post.Id;

                if (mediaEntry.State == EntityState.Detached)
                {
                    context.Add(media);
                }
                else
                {
                    mediaEntry.State = EntityState.Added;
                }
            }
            else if (mediaEntry.State == EntityState.Detached)
            {
                mediaEntry.State = EntityState.Modified;
            }
        }
    }

    /// <summary>
    /// Define o estado EF das revisões de agendamento (INSERT para novas, sem UPDATE indevido).
    /// </summary>
    /// <param name="context">Contexto do módulo.</param>
    /// <param name="post">Agregado atualizado.</param>
    /// <param name="existingRevisionIds">Identificadores já persistidos para o post.</param>
    private static void ApplyScheduleRevisionStates(
        DbContext context,
        OrganicPost post,
        IReadOnlySet<Guid> existingRevisionIds)
    {
        foreach (var revision in post.ScheduleRevisions)
        {
            var revisionEntry = context.Entry(revision);
            revisionEntry.State = existingRevisionIds.Contains(revision.Id)
                ? EntityState.Unchanged
                : EntityState.Added;
        }
    }

    /// <inheritdoc />
    public async Task<int> CountByWorkspaceAndStatusAsync(
        Guid workspaceId,
        OrganicPostStatus status,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var contextResult = await _contextAccessor.GetDbContextAsync(cancellationToken);
        if (contextResult.IsFailure)
        {
            throw new InvalidOperationException(contextResult.Error.Code);
        }

        return await contextResult.Value.OrganicPosts
            .AsNoTracking()
            .CountAsync(p => p.WorkspaceId == workspaceId && p.Status == status, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<OrganicPost>> ListByWorkspaceAndStatusAsync(
        Guid workspaceId,
        OrganicPostStatus status,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var contextResult = await _contextAccessor.GetDbContextAsync(cancellationToken);
        if (contextResult.IsFailure)
        {
            return Array.Empty<OrganicPost>();
        }

        return await contextResult.Value.OrganicPosts
            .AsNoTracking()
            .Where(p => p.WorkspaceId == workspaceId && p.Status == status)
            .OrderBy(p => p.ScheduledAtUtc)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<OrganicPostTractionCandidate>> ListPublishedForTractionAsync(
        DateTime publishedSinceUtc,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var contextResult = await _contextAccessor.GetDbContextAsync(cancellationToken);
        if (contextResult.IsFailure)
        {
            return Array.Empty<OrganicPostTractionCandidate>();
        }

        var posts = await contextResult.Value.OrganicPosts
            .AsNoTracking()
            .Include("_media")
            .Where(p =>
                p.Status == OrganicPostStatus.Published &&
                p.ScheduledAtUtc >= publishedSinceUtc &&
                p.PublishedExternalId != null &&
                p.PublishedExternalId != string.Empty)
            .ToListAsync(cancellationToken);
        RestoreMediaOrder(posts);

        return posts
            .Select(p =>
            {
                var primaryMedia = p.Media.OrderBy(m => m.SortOrder).FirstOrDefault();
                return new OrganicPostTractionCandidate(
                    p.Id,
                    p.WorkspaceId,
                    p.ConnectionId,
                    p.Platform,
                    p.ScheduledAtUtc,
                    p.PublishedExternalId!,
                    primaryMedia?.ObjectKey);
            })
            .ToList();
    }

    /// <inheritdoc />
    public async Task<OrganicPost?> GetByIdeaIdAsync(Guid ideaId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var contextResult = await _contextAccessor.GetDbContextAsync(cancellationToken);
        if (contextResult.IsFailure)
        {
            return null;
        }

        return await contextResult.Value.OrganicPosts
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.IdeaId == ideaId, cancellationToken);
    }

    /// <summary>
    /// Reordena a mídia materializada de cada post pelo <c>SortOrder</c> persistido.
    /// </summary>
    /// <param name="posts">Posts recém-carregados com a coleção <c>_media</c>.</param>
    private static void RestoreMediaOrder(IEnumerable<OrganicPost> posts)
    {
        foreach (var post in posts)
        {
            post.RestoreMediaOrder();
        }
    }
}
