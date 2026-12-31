using Microsoft.EntityFrameworkCore;
using SocialPublishing.Application.Abstractions;
using SocialPublishing.Domain.Ideation;

namespace SocialPublishing.Infrastructure.Persistence.Repositories;

/// <summary>
/// Implementação EF Core de <see cref="IContentIdeaPackMaterializationRepository"/>.
/// </summary>
public sealed class ContentIdeaPackMaterializationRepository : IContentIdeaPackMaterializationRepository
{
    private readonly SocialPublishingDbContextAccessor _contextAccessor;

    /// <summary>
    /// Inicializa o repositório.
    /// </summary>
    /// <param name="contextAccessor">Acessor scoped do contexto social.</param>
    public ContentIdeaPackMaterializationRepository(SocialPublishingDbContextAccessor contextAccessor)
    {
        _contextAccessor = contextAccessor ?? throw new ArgumentNullException(nameof(contextAccessor));
    }

    /// <inheritdoc />
    public async Task<ContentIdeaPackMaterialization?> GetByPackIdAsync(
        Guid packId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var contextResult = await _contextAccessor.GetDbContextAsync(cancellationToken);
        if (contextResult.IsFailure)
        {
            return null;
        }

        return await contextResult.Value.Set<ContentIdeaPackMaterialization>()
            .FirstOrDefaultAsync(m => m.PackId == packId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task AddAsync(
        ContentIdeaPackMaterialization materialization,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var contextResult = await _contextAccessor.GetDbContextAsync(cancellationToken);
        if (contextResult.IsFailure)
        {
            throw new InvalidOperationException(contextResult.Error.Code);
        }

        await contextResult.Value.Set<ContentIdeaPackMaterialization>().AddAsync(materialization, cancellationToken);
    }

    /// <inheritdoc />
    public async Task UpdateAsync(
        ContentIdeaPackMaterialization materialization,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var contextResult = await _contextAccessor.GetDbContextAsync(cancellationToken);
        if (contextResult.IsFailure)
        {
            throw new InvalidOperationException(contextResult.Error.Code);
        }

        var tracked = contextResult.Value.ChangeTracker.Entries<ContentIdeaPackMaterialization>()
            .FirstOrDefault(entry => entry.Entity.Id == materialization.Id);
        if (tracked is null)
        {
            contextResult.Value.Set<ContentIdeaPackMaterialization>().Update(materialization);
        }

        await Task.CompletedTask;
    }
}
