using Agents.Domain.Dossiers;

namespace Agents.Application.Paid;

/// <summary>
/// Fatia padrão quando o host ainda não registrou a porta. Conta desconectada e moeda <c>BRL</c>.
/// </summary>
public sealed class DisconnectedPaidPlanWorkspaceContext : IPaidPlanWorkspaceContext
{
    /// <inheritdoc />
    public Task<PaidPlanWorkspaceSlice> GetAsync(
        Guid workspaceId,
        AcquisitionChannel network,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(new PaidPlanWorkspaceSlice(false, "BRL", null));
    }
}
