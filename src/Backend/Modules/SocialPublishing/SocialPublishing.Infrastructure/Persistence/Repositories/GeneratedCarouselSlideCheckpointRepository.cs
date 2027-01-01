using Microsoft.EntityFrameworkCore;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Domain.Posts;

namespace SocialPublishing.Infrastructure.Persistence.Repositories;

/// <summary>
/// Implementação EF Core de <see cref="IGeneratedCarouselSlideCheckpointRepository"/>.
/// </summary>
public sealed class GeneratedCarouselSlideCheckpointRepository : IGeneratedCarouselSlideCheckpointRepository
{
    private readonly SocialPublishingDbContextAccessor _contextAccessor;

    /// <summary>
    /// Inicializa o repositório.
    /// </summary>
    /// <param name="contextAccessor">Acessor scoped do contexto social.</param>
    public GeneratedCarouselSlideCheckpointRepository(SocialPublishingDbContextAccessor contextAccessor)
    {
        _contextAccessor = contextAccessor ?? throw new ArgumentNullException(nameof(contextAccessor));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<GeneratedCarouselSlideCheckpoint>> ListByPostIdAsync(
        Guid postId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await GetContextAsync(cancellationToken);
        if (context is null)
        {
            return [];
        }

        return await context.Set<GeneratedCarouselSlideCheckpoint>()
            .Where(item => item.PostId == postId)
            .OrderBy(item => item.SlideIndex)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task UpsertAsync(
        GeneratedCarouselSlideCheckpoint checkpoint,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await GetContextAsync(cancellationToken)
            ?? throw new InvalidOperationException("Social.TenantRequired");

        var existing = await context.Set<GeneratedCarouselSlideCheckpoint>()
            .FirstOrDefaultAsync(
                item => item.PostId == checkpoint.PostId && item.SlideIndex == checkpoint.SlideIndex,
                cancellationToken);
        if (existing is not null)
        {
            context.Remove(existing);
        }

        await context.Set<GeneratedCarouselSlideCheckpoint>().AddAsync(checkpoint, cancellationToken);
    }

    /// <inheritdoc />
    public async Task DeleteByPostIdAsync(Guid postId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await GetContextAsync(cancellationToken)
            ?? throw new InvalidOperationException("Social.TenantRequired");
        var items = await context.Set<GeneratedCarouselSlideCheckpoint>()
            .Where(item => item.PostId == postId)
            .ToListAsync(cancellationToken);
        context.RemoveRange(items);
    }

    private async Task<SocialPublishingDbContext?> GetContextAsync(CancellationToken cancellationToken)
    {
        var contextResult = await _contextAccessor.GetDbContextAsync(cancellationToken);
        return contextResult.IsFailure ? null : contextResult.Value;
    }
}
