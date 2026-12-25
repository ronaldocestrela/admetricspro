using Agents.Application.Proposals.DTOs;
using Agents.Domain.Proposals;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Tenants;
using Microsoft.Extensions.Logging;
using Tenants.Application.Audit.Repositories;
using Tenants.Application.Persistence;

namespace WebApi.ProposalAudit;

/// <summary>
/// Grava a decisão de proposta no <see cref="TenantAuditLog"/> depois do commit de Agents.
/// </summary>
public sealed class AgentsProposalDecisionAudit : IAgentsProposalDecisionAudit
{
    private readonly ITenantAuditLogRepository _auditRepository;
    private readonly ITenantUnitOfWork _unitOfWork;
    private readonly ICurrentUserContext _currentUser;
    private readonly ILogger<AgentsProposalDecisionAudit> _logger;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AgentsProposalDecisionAudit"/>.
    /// </summary>
    /// <param name="auditRepository">Repositório da trilha imutável do inquilino.</param>
    /// <param name="unitOfWork">Unidade de trabalho do banco operacional do tenant.</param>
    /// <param name="currentUser">Usuário autenticado da requisição.</param>
    /// <param name="logger">Registrador de falhas de auditoria.</param>
    public AgentsProposalDecisionAudit(
        ITenantAuditLogRepository auditRepository,
        ITenantUnitOfWork unitOfWork,
        ICurrentUserContext currentUser,
        ILogger<AgentsProposalDecisionAudit> logger)
    {
        _auditRepository = auditRepository ?? throw new ArgumentNullException(nameof(auditRepository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    public async Task RecordAsync(
        AgentProposalDecisionDto decision,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(decision);

        var action = decision.Status == ProposalStatus.Rejected
            ? "Agents.ProposalRejected"
            : "Agents.ProposalApproved";
        var details =
            $"workspace={decision.WorkspaceId:D}; kind={decision.AgentKind}; version={decision.Version}; comment={decision.Comment ?? string.Empty}";

        var created = TenantAuditLog.Create(
            Guid.NewGuid(),
            _currentUser.UserId ?? decision.DecidedByUserId,
            _currentUser.UserEmail ?? string.Empty,
            action,
            "AgentProposal",
            decision.ProposalId.ToString(),
            details,
            ipAddress,
            DateTime.UtcNow);

        if (created.IsFailure)
        {
            _logger.LogWarning(
                "Auditoria da proposta {ProposalId} não foi gravada: {ErrorCode}.",
                decision.ProposalId,
                created.Error.Code);
            return;
        }

        try
        {
            await _auditRepository.AddAsync(created.Value, cancellationToken);
            await _unitOfWork.CommitAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogWarning(
                exception,
                "Falha ao persistir auditoria da proposta {ProposalId}. A decisão permanece gravada.",
                decision.ProposalId);
        }
    }
}
