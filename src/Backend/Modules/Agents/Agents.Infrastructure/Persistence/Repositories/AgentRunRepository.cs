using Agents.Application.Abstractions;
using Agents.Domain.Runs;
using Microsoft.EntityFrameworkCore;

namespace Agents.Infrastructure.Persistence.Repositories;

/// <summary>
/// Implementação EF Core de <see cref="IAgentRunRepository"/>.
/// </summary>
public sealed class AgentRunRepository : IAgentRunRepository
{
    private readonly AgentsDbContextAccessor _contextAccessor;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AgentRunRepository"/>.
    /// </summary>
    /// <param name="contextAccessor">Acessor scoped do contexto agents.</param>
    public AgentRunRepository(AgentsDbContextAccessor contextAccessor)
    {
        _contextAccessor = contextAccessor ?? throw new ArgumentNullException(nameof(contextAccessor));
    }

    /// <inheritdoc />
    public async Task<AgentRun?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        return await context.AgentRuns
            .AsNoTracking()
            .FirstOrDefaultAsync(run => run.Id == id, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<AgentRun?> GetLatestByIdempotencyKeyAsync(
        Guid workspaceId,
        AgentKind kind,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        return await context.AgentRuns
            .AsNoTracking()
            .Where(run => run.WorkspaceId == workspaceId
                && run.Kind == kind
                && run.IdempotencyKey == idempotencyKey)
            .OrderByDescending(run => run.Attempt)
            .ThenByDescending(run => run.QueuedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task AddAsync(AgentRun run, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        await context.AgentRuns.AddAsync(run, cancellationToken);
    }

    /// <inheritdoc />
    public async Task UpdateAsync(AgentRun run, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        DetachOtherInstance(context, run);

        if (context.Entry(run).State == EntityState.Detached)
        {
            context.Attach(run);
        }

        context.Entry(run).State = EntityState.Modified;
    }

    /// <inheritdoc />
    public async Task<int> CountByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        return await context.AgentRuns
            .AsNoTracking()
            .CountAsync(run => run.WorkspaceId == workspaceId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AgentRun>> ListByWorkspaceAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        return await context.AgentRuns
            .AsNoTracking()
            .Where(run => run.WorkspaceId == workspaceId)
            .ToListAsync(cancellationToken);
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

    private static void DetachOtherInstance(AgentsDbContext context, AgentRun run)
    {
        var tracked = context.ChangeTracker.Entries<AgentRun>()
            .FirstOrDefault(entry => entry.Entity.Id == run.Id);
        if (tracked is not null && !ReferenceEquals(tracked.Entity, run))
        {
            tracked.State = EntityState.Detached;
        }
    }
}
