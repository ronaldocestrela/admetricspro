using Agents.Application.Abstractions;
using Agents.Domain.Dossiers;
using Microsoft.EntityFrameworkCore;

namespace Agents.Infrastructure.Persistence.Repositories;

/// <summary>
/// Implementação EF Core de <see cref="IClientDossierRepository"/>.
/// </summary>
public sealed class ClientDossierRepository : IClientDossierRepository
{
    private readonly AgentsDbContextAccessor _contextAccessor;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="ClientDossierRepository"/>.
    /// </summary>
    /// <param name="contextAccessor">Acessor scoped do contexto agents.</param>
    public ClientDossierRepository(AgentsDbContextAccessor contextAccessor)
    {
        _contextAccessor = contextAccessor ?? throw new ArgumentNullException(nameof(contextAccessor));
    }

    /// <inheritdoc />
    public async Task<ClientDossier?> GetCurrentByWorkspaceAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        return await context.ClientDossiers
            .AsNoTracking()
            .Where(dossier => dossier.WorkspaceId == workspaceId && dossier.Status == DossierStatus.Current)
            .OrderByDescending(dossier => dossier.Version)
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ClientDossier>> ListCurrentAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        return await context.ClientDossiers
            .AsNoTracking()
            .Where(dossier => dossier.Status == DossierStatus.Current)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task AddAsync(ClientDossier dossier, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        await context.ClientDossiers.AddAsync(dossier, cancellationToken);
    }

    /// <inheritdoc />
    public async Task UpdateAsync(ClientDossier dossier, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        DetachOtherInstance(context, dossier);

        if (context.Entry(dossier).State == EntityState.Detached)
        {
            context.Attach(dossier);
        }

        context.Entry(dossier).State = EntityState.Modified;
    }

    private async Task<AgentsDbContext> RequireContextAsync(CancellationToken cancellationToken)
    {
        var contextResult = await _contextAccessor.GetDbContextAsync(cancellationToken);
        if (contextResult.IsFailure)
        {
            throw new InvalidOperationException(contextResult.Error.Code);
        }

        return contextResult.Value;
    }

    private static void DetachOtherInstance(AgentsDbContext context, ClientDossier dossier)
    {
        var tracked = context.ChangeTracker.Entries<ClientDossier>()
            .FirstOrDefault(entry => entry.Entity.Id == dossier.Id);
        if (tracked is not null && !ReferenceEquals(tracked.Entity, dossier))
        {
            tracked.State = EntityState.Detached;
        }
    }
}
