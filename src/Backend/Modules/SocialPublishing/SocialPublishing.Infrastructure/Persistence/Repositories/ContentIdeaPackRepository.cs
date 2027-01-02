using Microsoft.EntityFrameworkCore;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Domain.Ideation;

namespace SocialPublishing.Infrastructure.Persistence.Repositories;

/// <summary>
/// Implementação EF Core de <see cref="IContentIdeaPackRepository"/>.
/// </summary>
public sealed class ContentIdeaPackRepository : IContentIdeaPackRepository
{
    private readonly SocialPublishingDbContextAccessor _contextAccessor;

    /// <summary>
    /// Inicializa o repositório.
    /// </summary>
    /// <param name="contextAccessor">Acessor scoped do contexto social.</param>
    public ContentIdeaPackRepository(SocialPublishingDbContextAccessor contextAccessor)
    {
        _contextAccessor = contextAccessor ?? throw new ArgumentNullException(nameof(contextAccessor));
    }

    /// <inheritdoc />
    public async Task<ContentIdeaPack?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await GetContextAsync(cancellationToken);
        if (context is null)
        {
            return null;
        }

        return await context.Set<ContentIdeaPack>()
            .AsNoTracking()
            .Include("_ideas")
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<ContentIdeaPack?> GetByIdeaIdAsync(Guid ideaId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await GetContextAsync(cancellationToken);
        if (context is null)
        {
            return null;
        }

        var packId = await context.Set<ContentIdea>()
            .AsNoTracking()
            .Where(idea => idea.Id == ideaId)
            .Select(idea => idea.PackId)
            .FirstOrDefaultAsync(cancellationToken);
        if (packId == Guid.Empty)
        {
            return null;
        }

        return await GetByIdAsync(packId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<ContentIdeaPack?> GetByRunIdAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await GetContextAsync(cancellationToken);
        if (context is null)
        {
            return null;
        }

        return await context.Set<ContentIdeaPack>()
            .Include("_ideas")
            .FirstOrDefaultAsync(p => p.RunId == runId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ContentIdeaPack>> ListApprovedByWorkspaceAndRangeAsync(
        Guid workspaceId,
        DateOnly rangeStart,
        DateOnly rangeEnd,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await GetContextAsync(cancellationToken);
        if (context is null)
        {
            return [];
        }

        return await context.Set<ContentIdeaPack>()
            .AsNoTracking()
            .Include("_ideas")
            .Where(p => p.WorkspaceId == workspaceId
                        && p.Status == ContentIdeaPackStatus.Approved
                        && p.RangeStart <= rangeEnd
                        && p.RangeEnd >= rangeStart)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task AddAsync(ContentIdeaPack pack, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await GetContextAsync(cancellationToken)
            ?? throw new InvalidOperationException(SocialPublishingContextMissing);
        await context.Set<ContentIdeaPack>().AddAsync(pack, cancellationToken);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(ContentIdeaPack pack, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await GetContextAsync(cancellationToken)
            ?? throw new InvalidOperationException(SocialPublishingContextMissing);
        context.Set<ContentIdeaPack>().Remove(pack);
        await Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task<ContentIdeaPack?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await GetContextAsync(cancellationToken);
        if (context is null)
        {
            return null;
        }

        return await context.Set<ContentIdeaPack>()
            .Include("_ideas")
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
    }

    /// <inheritdoc />
    public async Task UpdateAsync(ContentIdeaPack pack, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await GetContextAsync(cancellationToken)
            ?? throw new InvalidOperationException(SocialPublishingContextMissing);

        var tracked = context.ChangeTracker.Entries<ContentIdeaPack>()
            .FirstOrDefault(entry => entry.Entity.Id == pack.Id);
        if (tracked is null)
        {
            context.Set<ContentIdeaPack>().Update(pack);
        }

        await Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ContentIdeaPack>> ListByWorkspaceAndStatusAsync(
        Guid workspaceId,
        ContentIdeaPackStatus status,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await GetContextAsync(cancellationToken);
        if (context is null)
        {
            return [];
        }

        return await context.Set<ContentIdeaPack>()
            .AsNoTracking()
            .Include("_ideas")
            .Where(p => p.WorkspaceId == workspaceId && p.Status == status)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ContentIdeaPack>> ListByWorkspaceAndRangeAsync(
        Guid workspaceId,
        DateOnly rangeStart,
        DateOnly rangeEnd,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await GetContextAsync(cancellationToken);
        if (context is null)
        {
            return [];
        }

        return await context.Set<ContentIdeaPack>()
            .AsNoTracking()
            .Include("_ideas")
            .Where(p => p.WorkspaceId == workspaceId
                        && p.RangeStart <= rangeEnd
                        && p.RangeEnd >= rangeStart)
            .ToListAsync(cancellationToken);
    }

    private const string SocialPublishingContextMissing = "Social.TenantRequired";

    private async Task<SocialPublishingDbContext?> GetContextAsync(CancellationToken cancellationToken)
    {
        var contextResult = await _contextAccessor.GetDbContextAsync(cancellationToken);
        return contextResult.IsFailure ? null : contextResult.Value;
    }
}
