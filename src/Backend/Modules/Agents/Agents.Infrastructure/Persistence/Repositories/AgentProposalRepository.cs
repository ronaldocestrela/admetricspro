using Agents.Application.Abstractions;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;
using Microsoft.EntityFrameworkCore;

namespace Agents.Infrastructure.Persistence.Repositories;

/// <summary>
/// Implementação EF Core de <see cref="IAgentProposalRepository"/>.
/// </summary>
public sealed class AgentProposalRepository : IAgentProposalRepository
{
    private readonly AgentsDbContextAccessor _contextAccessor;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AgentProposalRepository"/>.
    /// </summary>
    /// <param name="contextAccessor">Acessor scoped do contexto agents.</param>
    public AgentProposalRepository(AgentsDbContextAccessor contextAccessor)
    {
        _contextAccessor = contextAccessor ?? throw new ArgumentNullException(nameof(contextAccessor));
    }

    /// <inheritdoc />
    public async Task<AgentProposal?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var contextResult = await _contextAccessor.GetDbContextAsync(cancellationToken);
        if (contextResult.IsFailure)
        {
            return null;
        }

        return await contextResult.Value.AgentProposals
            .AsNoTracking()
            .Include(proposal => proposal.Decision)
            .FirstOrDefaultAsync(proposal => proposal.Id == id, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<AgentProposal?> GetByRunIdAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var contextResult = await _contextAccessor.GetDbContextAsync(cancellationToken);
        if (contextResult.IsFailure)
        {
            return null;
        }

        return await contextResult.Value.AgentProposals
            .AsNoTracking()
            .Include(proposal => proposal.Decision)
            .Where(proposal => proposal.RunId == runId)
            .OrderByDescending(proposal => proposal.Version)
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task AddAsync(AgentProposal proposal, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        await context.AgentProposals.AddAsync(proposal, cancellationToken);
    }

    /// <inheritdoc />
    public async Task UpdateAsync(AgentProposal proposal, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);

        var decision = proposal.Decision;
        var decisionIsNew = false;
        if (decision is not null)
        {
            decisionIsNew = !await context.Set<ApprovalDecision>()
                .AsNoTracking()
                .AnyAsync(item => item.Id == decision.Id, cancellationToken);
        }

        var tracked = context.ChangeTracker.Entries<AgentProposal>()
            .FirstOrDefault(entry => entry.Entity.Id == proposal.Id);
        if (tracked is not null && !ReferenceEquals(tracked.Entity, proposal))
        {
            if (tracked.Entity.Decision is not null)
            {
                context.Entry(tracked.Entity.Decision).State = EntityState.Detached;
            }

            tracked.State = EntityState.Detached;
        }

        if (context.Entry(proposal).State == EntityState.Detached)
        {
            context.Attach(proposal);
        }

        context.Entry(proposal).State = EntityState.Modified;

        if (decision is not null)
        {
            context.Entry(decision).State = decisionIsNew ? EntityState.Added : EntityState.Modified;
        }
    }

    /// <inheritdoc />
    public async Task<int> CountByWorkspaceAndStatusAsync(
        Guid workspaceId,
        ProposalStatus status,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        return await context.AgentProposals
            .AsNoTracking()
            .CountAsync(
                proposal => proposal.WorkspaceId == workspaceId && proposal.Status == status,
                cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AgentProposal>> ListApprovedByWorkspaceAndKindAsync(
        Guid workspaceId,
        AgentKind kind,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        return await context.AgentProposals
            .AsNoTracking()
            .Include(proposal => proposal.Decision)
            .Where(proposal =>
                proposal.WorkspaceId == workspaceId
                && proposal.Kind == kind
                && proposal.Status == ProposalStatus.Approved)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<AgentProposal?> GetCurrentApprovedByWorkspaceAndKindAsync(
        Guid workspaceId,
        AgentKind kind,
        CancellationToken cancellationToken = default)
    {
        var approved = await ListApprovedByWorkspaceAndKindAsync(workspaceId, kind, cancellationToken);
        var current = AgentProposal.SelectCurrentApproved(approved);
        return current.IsSuccess ? current.Value : null;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AgentProposal>> ListPendingByWorkspaceAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        return await context.AgentProposals
            .AsNoTracking()
            .Where(proposal =>
                proposal.WorkspaceId == workspaceId
                && proposal.Status == ProposalStatus.PendingApproval)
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
}
