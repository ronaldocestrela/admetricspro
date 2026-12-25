using Agents.Application.Abstractions;
using Agents.Domain.Usage;
using Microsoft.EntityFrameworkCore;

namespace Agents.Infrastructure.Persistence.Repositories;

/// <summary>
/// Implementação EF Core de <see cref="IAgentUsageLedgerRepository"/>.
/// </summary>
public sealed class AgentUsageLedgerRepository : IAgentUsageLedgerRepository
{
    private readonly AgentsDbContextAccessor _contextAccessor;

    /// <summary>
    /// Inicializa o repositório com o acessor do contexto agents.
    /// </summary>
    /// <param name="contextAccessor">Acessor scoped do contexto agents.</param>
    public AgentUsageLedgerRepository(AgentsDbContextAccessor contextAccessor)
    {
        _contextAccessor = contextAccessor ?? throw new ArgumentNullException(nameof(contextAccessor));
    }

    /// <inheritdoc />
    public async Task<AgentUsageMonth> GetOrCreateMonthAsync(
        int year,
        int month,
        AgentUsageClass usageClass,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        var existing = await context.AgentUsageMonths
            .FirstOrDefaultAsync(
                row => row.PeriodYear == year && row.PeriodMonth == month && row.Class == usageClass,
                cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var created = AgentUsageMonth.Open(year, month, usageClass);
        await context.AgentUsageMonths.AddAsync(created, cancellationToken);
        return created;
    }

    /// <inheritdoc />
    public async Task AddReservationAsync(AgentUsageReservation reservation, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        await context.AgentUsageReservations.AddAsync(reservation, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AgentUsageReservation>> ListByRunIdAsync(
        Guid runId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = await RequireContextAsync(cancellationToken);
        return await context.AgentUsageReservations
            .Where(reservation => reservation.RunId == runId)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public Task UpdateMonthAsync(AgentUsageMonth month, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(month);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task UpdateReservationAsync(AgentUsageReservation reservation, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(reservation);
        return Task.CompletedTask;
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
