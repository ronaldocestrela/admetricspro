using Agents.Application.Abstractions;
using Agents.Application.Proposals.DTOs;
using Agents.Domain;
using Agents.Domain.Proposals;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Proposals.Commands.DecideAgentProposal;

/// <summary>
/// Aplica a decisão humana na proposta pendente e commita status e <see cref="ApprovalDecision"/> juntos.
/// Aprovar aposenta a proposta <see cref="ProposalStatus.Approved"/> anterior do mesmo workspace e kind.
/// </summary>
public sealed class DecideAgentProposalCommandHandler
    : ICommandHandler<DecideAgentProposalCommand, AgentProposalDecisionDto>
{
    private readonly IAgentProposalRepository _proposals;
    private readonly IAgentsUnitOfWork _unitOfWork;
    private readonly ICurrentUserContext _currentUser;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="DecideAgentProposalCommandHandler"/>.
    /// </summary>
    /// <param name="proposals">Repositório das propostas no banco do tenant.</param>
    /// <param name="unitOfWork">Unidade de trabalho do bounded context Agents.</param>
    /// <param name="currentUser">Usuário autenticado da requisição.</param>
    public DecideAgentProposalCommandHandler(
        IAgentProposalRepository proposals,
        IAgentsUnitOfWork unitOfWork,
        ICurrentUserContext currentUser)
    {
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
    }

    /// <inheritdoc />
    public async Task<Result<AgentProposalDecisionDto>> Handle(
        DecideAgentProposalCommand request,
        CancellationToken cancellationToken)
    {
        if (request.WorkspaceId == Guid.Empty)
        {
            return Result<AgentProposalDecisionDto>.Failure(AgentsErrors.WorkspaceRequired);
        }

        if (request.ProposalId == Guid.Empty)
        {
            return Result<AgentProposalDecisionDto>.Failure(AgentsErrors.ProposalNotFound);
        }

        if (_currentUser.UserId is not { } userId || userId == Guid.Empty)
        {
            return Result<AgentProposalDecisionDto>.Failure(
                Error.Unauthorized("Auth.Unauthorized", "Operação requer autenticação de usuário no inquilino."));
        }

        var proposal = await _proposals.GetByIdAsync(request.ProposalId, cancellationToken);
        if (proposal is null || proposal.WorkspaceId != request.WorkspaceId)
        {
            return Result<AgentProposalDecisionDto>.Failure(AgentsErrors.ProposalNotFound);
        }

        var decidedAtUtc = DateTime.UtcNow;
        var decision = request.Decision == AgentProposalDecision.Reject
            ? proposal.Reject(userId, decidedAtUtc, request.Comment)
            : proposal.Approve(userId, decidedAtUtc, request.Comment);
        if (decision.IsFailure)
        {
            return Result<AgentProposalDecisionDto>.Failure(decision.Error);
        }

        if (request.Decision == AgentProposalDecision.Approve)
        {
            var retire = await RetirePreviousApprovedAsync(proposal, cancellationToken);
            if (retire.IsFailure)
            {
                return Result<AgentProposalDecisionDto>.Failure(retire.Error);
            }
        }

        await _proposals.UpdateAsync(proposal, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);
        return Result<AgentProposalDecisionDto>.Success(AgentProposalDecisionDto.From(proposal));
    }

    /// <summary>
    /// Aposenta as propostas aprovadas anteriores do mesmo workspace e kind, sem commitar.
    /// </summary>
    /// <param name="proposal">Proposta recém-aprovada, que permanece vigente.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Sucesso ou falha de transição da proposta anterior.</returns>
    private async Task<Result> RetirePreviousApprovedAsync(
        AgentProposal proposal,
        CancellationToken cancellationToken)
    {
        var approved = await _proposals.ListApprovedByWorkspaceAndKindAsync(
            proposal.WorkspaceId,
            proposal.Kind,
            cancellationToken);

        foreach (var previous in approved)
        {
            if (previous.Id == proposal.Id)
            {
                continue;
            }

            var retired = previous.MarkSuperseded();
            if (retired.IsFailure)
            {
                return retired;
            }

            await _proposals.UpdateAsync(previous, cancellationToken);
        }

        return Result.Success();
    }
}
