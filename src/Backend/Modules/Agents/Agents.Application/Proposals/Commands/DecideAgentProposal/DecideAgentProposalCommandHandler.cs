using Agents.Application.Abstractions;
using Agents.Application.Proposals.DTOs;
using Agents.Domain;
using Agents.Domain.Handoffs;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;
using Agents.Domain.Strategy;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Proposals.Commands.DecideAgentProposal;

/// <summary>
/// Aplica a decisão humana na proposta pendente e commita status e <see cref="ApprovalDecision"/> juntos.
/// Aprovar aposenta a proposta <see cref="ProposalStatus.Approved"/> anterior do mesmo workspace e kind.
/// Aprovar <see cref="AgentKind.Strategist"/> abre os handoffs vigentes no mesmo commit.
/// </summary>
public sealed class DecideAgentProposalCommandHandler
    : ICommandHandler<DecideAgentProposalCommand, AgentProposalDecisionDto>
{
    private readonly IAgentProposalRepository _proposals;
    private readonly IClientDossierRepository _dossiers;
    private readonly IAgentHandoffRepository _handoffs;
    private readonly IAgentsUnitOfWork _unitOfWork;
    private readonly ICurrentUserContext _currentUser;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="DecideAgentProposalCommandHandler"/>.
    /// </summary>
    /// <param name="proposals">Repositório das propostas no banco do tenant.</param>
    /// <param name="dossiers">Repositório do dossiê vigente, lido só na aprovação da estratégia.</param>
    /// <param name="handoffs">Repositório dos handoffs no banco do tenant.</param>
    /// <param name="unitOfWork">Unidade de trabalho do bounded context Agents.</param>
    /// <param name="currentUser">Usuário autenticado da requisição.</param>
    public DecideAgentProposalCommandHandler(
        IAgentProposalRepository proposals,
        IClientDossierRepository dossiers,
        IAgentHandoffRepository handoffs,
        IAgentsUnitOfWork unitOfWork,
        ICurrentUserContext currentUser)
    {
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
        _dossiers = dossiers ?? throw new ArgumentNullException(nameof(dossiers));
        _handoffs = handoffs ?? throw new ArgumentNullException(nameof(handoffs));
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

        if (request.Decision == AgentProposalDecision.Approve && proposal.Kind == AgentKind.Strategist)
        {
            var dossier = await _dossiers.GetCurrentByWorkspaceAsync(proposal.WorkspaceId, cancellationToken);
            if (dossier is null)
            {
                return Result<AgentProposalDecisionDto>.Failure(AgentsErrors.DossierNotFound);
            }

            var document = DigitalStrategyDocument.Create(proposal.PayloadJson);
            if (document.IsFailure)
            {
                return Result<AgentProposalDecisionDto>.Failure(document.Error);
            }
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

            if (proposal.Kind == AgentKind.Strategist)
            {
                var opened = await OpenStrategyHandoffsAsync(proposal, decidedAtUtc, cancellationToken);
                if (opened.IsFailure)
                {
                    return Result<AgentProposalDecisionDto>.Failure(opened.Error);
                }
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

    /// <summary>
    /// Marca os handoffs vigentes do workspace como obsoletos e abre os da estratégia recém-aprovada.
    /// </summary>
    /// <param name="strategy">Estratégia recém-aprovada.</param>
    /// <param name="createdAtUtc">Instante UTC da abertura.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Sucesso ou falha de dossiê ou de abertura.</returns>
    private async Task<Result> OpenStrategyHandoffsAsync(
        AgentProposal strategy,
        DateTime createdAtUtc,
        CancellationToken cancellationToken)
    {
        var dossier = await _dossiers.GetCurrentByWorkspaceAsync(strategy.WorkspaceId, cancellationToken);
        if (dossier is null)
        {
            return Result.Failure(AgentsErrors.DossierNotFound);
        }

        var current = await _handoffs.ListCurrentByWorkspaceAsync(strategy.WorkspaceId, cancellationToken);
        foreach (var previous in current)
        {
            var stale = previous.MarkStale();
            if (stale.IsFailure)
            {
                return stale;
            }

            await _handoffs.UpdateAsync(previous, cancellationToken);
        }

        var opened = AgentHandoff.OpenFromApprovedStrategy(strategy, dossier, createdAtUtc);
        if (opened.IsFailure)
        {
            return Result.Failure(opened.Error);
        }

        foreach (var handoff in opened.Value)
        {
            await _handoffs.AddAsync(handoff, cancellationToken);
        }

        return Result.Success();
    }
}
