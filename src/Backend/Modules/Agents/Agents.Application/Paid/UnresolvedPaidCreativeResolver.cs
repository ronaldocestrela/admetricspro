using Agents.Domain;
using Agents.Domain.Paid;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Paid;

/// <summary>
/// Resolvedor padrão quando o host ainda não registrou a porta. Recusa qualquer criativo.
/// </summary>
public sealed class UnresolvedPaidCreativeResolver : IPaidCreativeResolver
{
    /// <inheritdoc />
    public Task<Result> ResolveAsync(
        Guid workspaceId,
        PaidCreativeReference creative,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Result.Failure(PaidErrors.PlanInvalid));
    }
}
