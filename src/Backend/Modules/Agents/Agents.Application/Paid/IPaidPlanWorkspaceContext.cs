using Agents.Domain.Dossiers;

namespace Agents.Application.Paid;

/// <summary>
/// Fatia do workspace usada na aprovação do plano: conexão, moeda e teto mensal.
/// </summary>
/// <param name="AccountConnected">Se existe conta da rede no workspace.</param>
/// <param name="Currency">Moeda ISO. Sem conta, <c>BRL</c>.</param>
/// <param name="WorkspaceMonthlyCap">Teto mensal do workspace, ou nulo.</param>
public sealed record PaidPlanWorkspaceSlice(
    bool AccountConnected,
    string Currency,
    decimal? WorkspaceMonthlyCap);

/// <summary>
/// Porta do host que lê conexão, moeda e teto sem Agents abrir o banco operacional.
/// </summary>
public interface IPaidPlanWorkspaceContext
{
    /// <summary>
    /// Lê a fatia da rede no workspace.
    /// </summary>
    /// <param name="workspaceId">Workspace do plano.</param>
    /// <param name="network">Canal pago do plano.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Conexão, moeda e teto.</returns>
    Task<PaidPlanWorkspaceSlice> GetAsync(
        Guid workspaceId,
        AcquisitionChannel network,
        CancellationToken cancellationToken = default);
}
