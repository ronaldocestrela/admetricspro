using Agents.Application.Proposals.DTOs;

namespace WebApi.ProposalAudit;

/// <summary>
/// Contrato do host para gravar a decisão humana de proposta no <c>TenantAuditLog</c>.
/// </summary>
public interface IAgentsProposalDecisionAudit
{
    /// <summary>
    /// Grava a auditoria da decisão já persistida. Falha de auditoria não desfaz a decisão.
    /// </summary>
    /// <param name="decision">Decisão devolvida pelo comando de Agents.</param>
    /// <param name="ipAddress">IP de origem da requisição, quando disponível.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Tarefa de conclusão.</returns>
    Task RecordAsync(
        AgentProposalDecisionDto decision,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}
