using Agents.Application.Paid;
using Agents.Domain.Dossiers;
using Agents.Domain.Paid;
using Tenants.Application.Integrations.Repositories;
using Tenants.Application.Workspaces.Repositories;

namespace WebApi.AgentsRuns;

/// <summary>
/// Lê conta conectada, moeda e teto mensal do workspace no host.
/// </summary>
public sealed class HostPaidPlanWorkspaceContext : IPaidPlanWorkspaceContext
{
    private readonly IConnectedAdAccountRepository _accounts;
    private readonly IWorkspaceRepository _workspaces;

    /// <summary>
    /// Inicializa o contexto com as leituras operacionais do tenant.
    /// </summary>
    /// <param name="accounts">Contas de anúncio conectadas.</param>
    /// <param name="workspaces">Workspaces do tenant.</param>
    public HostPaidPlanWorkspaceContext(
        IConnectedAdAccountRepository accounts,
        IWorkspaceRepository workspaces)
    {
        _accounts = accounts ?? throw new ArgumentNullException(nameof(accounts));
        _workspaces = workspaces ?? throw new ArgumentNullException(nameof(workspaces));
    }

    /// <inheritdoc />
    public async Task<PaidPlanWorkspaceSlice> GetAsync(
        Guid workspaceId,
        AcquisitionChannel network,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var platform = PaidAgentKinds.ConnectedPlatformOf(network);
        var accounts = await _accounts.GetByWorkspaceIdAsync(workspaceId, cancellationToken);
        var match = accounts.FirstOrDefault(account =>
            platform is not null
            && string.Equals(account.Platform, platform, StringComparison.OrdinalIgnoreCase));

        var workspace = await _workspaces.GetByIdAsync(workspaceId, cancellationToken);
        var cap = workspace is null || workspace.MonthlyAdSpendBudget <= 0
            ? (decimal?)null
            : workspace.MonthlyAdSpendBudget;

        return new PaidPlanWorkspaceSlice(
            match is not null,
            string.IsNullOrWhiteSpace(match?.Currency) ? "BRL" : match.Currency.Trim().ToUpperInvariant(),
            cap);
    }
}
