using Microsoft.EntityFrameworkCore;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Domain.Ideation;

namespace SocialPublishing.Infrastructure.Persistence.Repositories;

/// <summary>
/// Implementação EF Core de <see cref="IContentIdeaPackGenerationRepository"/>.
/// </summary>
public sealed class ContentIdeaPackGenerationRepository : IContentIdeaPackGenerationRepository
{
    private readonly SocialPublishingDbContextAccessor _contextAccessor;

    /// <summary>
    /// Inicializa o repositório.
    /// </summary>
    /// <param name="contextAccessor">Acessor scoped do contexto social.</param>
    public ContentIdeaPackGenerationRepository(SocialPublishingDbContextAccessor contextAccessor)
    {
        _contextAccessor = contextAccessor ?? throw new ArgumentNullException(nameof(contextAccessor));
    }

    /// <inheritdoc />
    public async Task<ContentIdeaPackGeneration?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var contextResult = await _contextAccessor.GetDbContextAsync(cancellationToken);
        if (contextResult.IsFailure)
        {
            return null;
        }

        return await contextResult.Value.Set<ContentIdeaPackGeneration>()
            .FirstOrDefaultAsync(g => g.Id == id, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<ContentIdeaPackGeneration?> GetByRunIdAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var contextResult = await _contextAccessor.GetDbContextAsync(cancellationToken);
        if (contextResult.IsFailure)
        {
            return null;
        }

        return await contextResult.Value.Set<ContentIdeaPackGeneration>()
            .FirstOrDefaultAsync(g => g.RunId == runId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task AddAsync(ContentIdeaPackGeneration generation, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var contextResult = await _contextAccessor.GetDbContextAsync(cancellationToken);
        if (contextResult.IsFailure)
        {
            throw new InvalidOperationException(contextResult.Error.Code);
        }

        await contextResult.Value.Set<ContentIdeaPackGeneration>().AddAsync(generation, cancellationToken);
    }

    /// <inheritdoc />
    public async Task UpdateAsync(ContentIdeaPackGeneration generation, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var contextResult = await _contextAccessor.GetDbContextAsync(cancellationToken);
        if (contextResult.IsFailure)
        {
            throw new InvalidOperationException(contextResult.Error.Code);
        }

        var context = contextResult.Value;
        var entry = context.Entry(generation);
        if (entry.State == EntityState.Detached)
        {
            context.Set<ContentIdeaPackGeneration>().Update(generation);
        }

        await Task.CompletedTask;
    }
}
