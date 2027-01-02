using Agents.Application.Abstractions;
using Agents.Domain.Paid;
using Microsoft.EntityFrameworkCore;

namespace Agents.Infrastructure.Persistence.Repositories;

/// <summary>
/// Implementação EF Core de <see cref="IPaidAutonomyPolicyRepository"/>.
/// </summary>
public sealed class PaidAutonomyPolicyRepository : IPaidAutonomyPolicyRepository
{
    private readonly AgentsDbContextAccessor _contextAccessor;

    /// <summary>
    /// Inicializa o repositório.
    /// </summary>
    /// <param name="contextAccessor">Acessor scoped do contexto agents.</param>
    public PaidAutonomyPolicyRepository(AgentsDbContextAccessor contextAccessor)
    {
        _contextAccessor = contextAccessor ?? throw new ArgumentNullException(nameof(contextAccessor));
    }

    /// <inheritdoc />
    public async Task<PaidAutonomyPolicy?> GetByWorkspaceAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        return await context.PaidAutonomyPolicies
            .FirstOrDefaultAsync(policy => policy.WorkspaceId == workspaceId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task AddAsync(PaidAutonomyPolicy policy, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        await context.PaidAutonomyPolicies.AddAsync(policy, cancellationToken);
    }

    /// <inheritdoc />
    public async Task UpdateAsync(PaidAutonomyPolicy policy, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        if (context.Entry(policy).State == EntityState.Detached)
        {
            context.Attach(policy);
        }

        context.Entry(policy).State = EntityState.Modified;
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
