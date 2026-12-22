using Agents.Application.Abstractions;
using Agents.Domain.Handoffs;
using Agents.Domain.Runs;
using Microsoft.EntityFrameworkCore;

namespace Agents.Infrastructure.Persistence.Repositories;

/// <summary>
/// Implementação EF Core de <see cref="IAgentHandoffRepository"/>.
/// </summary>
public sealed class AgentHandoffRepository : IAgentHandoffRepository
{
    private readonly AgentsDbContextAccessor _contextAccessor;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AgentHandoffRepository"/>.
    /// </summary>
    /// <param name="contextAccessor">Acessor scoped do contexto agents.</param>
    public AgentHandoffRepository(AgentsDbContextAccessor contextAccessor)
    {
        _contextAccessor = contextAccessor ?? throw new ArgumentNullException(nameof(contextAccessor));
    }

    /// <inheritdoc />
    public async Task<AgentHandoff?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        return await context.AgentHandoffs
            .AsNoTracking()
            .FirstOrDefaultAsync(handoff => handoff.Id == id, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<AgentHandoff?> GetCurrentByWorkspaceAndDestinationAsync(
        Guid workspaceId,
        AgentKind destinationKind,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        return await context.AgentHandoffs
            .AsNoTracking()
            .FirstOrDefaultAsync(
                handoff => handoff.WorkspaceId == workspaceId
                    && handoff.DestinationKind == destinationKind
                    && handoff.Status == HandoffStatus.Current,
                cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AgentHandoff>> ListCurrentByWorkspaceAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        return await context.AgentHandoffs
            .AsNoTracking()
            .Where(handoff => handoff.WorkspaceId == workspaceId && handoff.Status == HandoffStatus.Current)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AgentHandoff>> ListByWorkspaceAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        return await context.AgentHandoffs
            .AsNoTracking()
            .Where(handoff => handoff.WorkspaceId == workspaceId)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task AddAsync(AgentHandoff handoff, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        await context.AgentHandoffs.AddAsync(handoff, cancellationToken);
    }

    /// <inheritdoc />
    public async Task UpdateAsync(AgentHandoff handoff, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        DetachOtherInstance(context, handoff);

        if (context.Entry(handoff).State == EntityState.Detached)
        {
            context.Attach(handoff);
        }

        context.Entry(handoff).State = EntityState.Modified;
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

    private static void DetachOtherInstance(AgentsDbContext context, AgentHandoff handoff)
    {
        var tracked = context.ChangeTracker.Entries<AgentHandoff>()
            .FirstOrDefault(entry => entry.Entity.Id == handoff.Id);
        if (tracked is not null && !ReferenceEquals(tracked.Entity, handoff))
        {
            tracked.State = EntityState.Detached;
        }
    }
}
