using Agents.Application.Dossiers.Commands.UpsertClientDossier;
using Agents.Application.Dossiers.DTOs;
using Agents.Application.Dossiers.Queries.GetClientDossier;
using Agents.Application.Paid.Commands.UpsertPaidAutonomyPolicy;
using Agents.Application.Paid.DTOs;
using Agents.Application.Paid.Queries.GetPaidAutonomyPolicy;
using Agents.Application.Handoffs.DTOs;
using Agents.Application.Handoffs.Queries.GetAgentHandoffs;
using Agents.Application.Proposals.Commands.DecideAgentProposal;
using Agents.Application.Proposals.DTOs;
using Agents.Application.Proposals.Queries.GetCurrentApprovedProposal;
using Agents.Application.Proposals.Queries.ListPendingAgentProposals;
using Agents.Application.Strategy.Queries.GetCurrentStrategy;
using Agents.Contracts.Strategy;
using Agents.Application.Runs.Commands.EnqueueAgentRun;
using Agents.Application.Runs.DTOs;
using Agents.Application.Runs.Queries.GetAgentRun;
using Agents.Application.Runs.Queries.ListAgentRuns;
using Agents.Application.Status.DTOs;
using Agents.Application.Status.Queries.GetAgentsModuleStatus;
using Agents.Domain;
using Agents.Domain.Dossiers;
using Agents.Domain.Paid;
using Agents.Domain.Runs;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Application.Tenants.Queries.GetTenantAgentUsageCeilings;
using BuildingBlocks.Domain.Primitives;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using WebApi.ProposalAudit;

namespace WebApi.Controllers.v1;

/// <summary>
/// Controlador HTTP do bounded context Agents (plataforma dos agentes).
/// </summary>
[Authorize(AuthenticationSchemes = "Tenant")]
[ApiController]
[Route("api/v1/agents")]
public sealed class AgentsController : ControllerBase
{
    private readonly ICommandBus _sender;
    private readonly IAgentsProposalDecisionAudit _decisionAudit;
    private readonly ITenantContextAccessor _tenants;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AgentsController"/>.
    /// </summary>
    /// <param name="sender">Mediador in-process ICommandBus.</param>
    /// <param name="decisionAudit">Auditoria da decisão humana, disparada pelo host após o commit.</param>
    /// <param name="tenants">Tenant resolvido no pipeline HTTP, usado para ler os tetos do plano.</param>
    public AgentsController(
        ICommandBus sender,
        IAgentsProposalDecisionAudit decisionAudit,
        ITenantContextAccessor tenants)
    {
        _sender = sender ?? throw new ArgumentNullException(nameof(sender));
        _decisionAudit = decisionAudit ?? throw new ArgumentNullException(nameof(decisionAudit));
        _tenants = tenants ?? throw new ArgumentNullException(nameof(tenants));
    }

    /// <summary>
    /// Obtém o resumo operacional do módulo Agents para o workspace informado.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace cliente.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Contagens de execuções e aprovações pendentes, ou falha de validação ou autorização.</returns>
    [HttpGet("status")]
    [EndpointSummary("Obtém o resumo operacional do módulo Agents para um workspace")]
    [ProducesResponseType(typeof(Result<AgentsModuleStatusDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<AgentsModuleStatusDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<AgentsModuleStatusDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<AgentsModuleStatusDto>), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<Result<AgentsModuleStatusDto>>> GetStatus(
        [FromQuery] Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        var result = await _sender.SendAsync(new GetAgentsModuleStatusQuery(workspaceId), cancellationToken);
        return Map(result);
    }

    /// <summary>
    /// Cria a primeira revisão do dossiê ou substitui a vigente por uma nova versão.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace cliente.</param>
    /// <param name="request">Briefing a gravar. Versão e status são definidos pelo agregado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>A revisão vigente após a gravação, ou falha de contrato ou autorização.</returns>
    [HttpPut("dossiers/{workspaceId:guid}")]
    [EndpointSummary("Cria ou substitui o dossiê vigente de um workspace")]
    [ProducesResponseType(typeof(Result<ClientDossierDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<ClientDossierDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<ClientDossierDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<ClientDossierDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<ClientDossierDto>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Result<ClientDossierDto>>> UpsertDossier(
        Guid workspaceId,
        [FromBody] UpsertClientDossierRequest? request,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<ClientDossierDto>.Failure(AgentsErrors.WorkspaceRequired));
        }

        if (request is null)
        {
            return BadRequest(Result<ClientDossierDto>.Failure(AgentsErrors.DossierInvalid));
        }

        var channels = ParseChannels(request.Channels);
        if (channels.IsFailure)
        {
            return BadRequest(Result<ClientDossierDto>.Failure(channels.Error));
        }

        var result = await _sender.SendAsync(
            new UpsertClientDossierCommand(
                workspaceId,
                request.SiteUrl,
                request.Offer,
                request.Icp,
                request.MonthlyMediaBudget,
                channels.Value,
                request.Market?.Country,
                request.Market?.City,
                request.Restrictions?.ForbiddenTerms,
                request.Restrictions?.Competitors,
                request.Restrictions?.DisallowedClaims,
                request.DestinationHostAllowlist),
            cancellationToken);

        return Map(result);
    }

    /// <summary>
    /// Obtém a revisão vigente do dossiê do workspace.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace cliente.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>A revisão vigente, ou falha quando não há dossiê, o workspace é vazio ou a autorização falta.</returns>
    [HttpGet("dossiers/{workspaceId:guid}")]
    [EndpointSummary("Obtém o dossiê vigente de um workspace")]
    [ProducesResponseType(typeof(Result<ClientDossierDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<ClientDossierDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<ClientDossierDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<ClientDossierDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<ClientDossierDto>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Result<ClientDossierDto>>> GetDossier(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<ClientDossierDto>.Failure(AgentsErrors.WorkspaceRequired));
        }

        var result = await _sender.SendAsync(new GetClientDossierQuery(workspaceId), cancellationToken);
        return Map(result);
    }

    /// <summary>
    /// Grava a política de autonomia paga do workspace.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace cliente.</param>
    /// <param name="request">Modo e piso. Corpo nulo devolve <c>Paid.PolicyInvalid</c>.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>A política gravada, ou falha de contrato ou autorização.</returns>
    [HttpPut("paid-policy/{workspaceId:guid}")]
    [EndpointSummary("Grava a política de autonomia paga de um workspace")]
    [ProducesResponseType(typeof(Result<PaidAutonomyPolicyDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<PaidAutonomyPolicyDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<PaidAutonomyPolicyDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<PaidAutonomyPolicyDto>), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<Result<PaidAutonomyPolicyDto>>> UpsertPaidPolicy(
        Guid workspaceId,
        [FromBody] UpsertPaidAutonomyPolicyRequest? request,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<PaidAutonomyPolicyDto>.Failure(AgentsErrors.WorkspaceRequired));
        }

        if (request is null
            || string.IsNullOrWhiteSpace(request.Mode)
            || !Enum.TryParse(request.Mode, ignoreCase: false, out PaidAutonomyMode mode)
            || !Enum.IsDefined(mode))
        {
            return BadRequest(Result<PaidAutonomyPolicyDto>.Failure(PaidErrors.PolicyInvalid));
        }

        var result = await _sender.SendAsync(
            new UpsertPaidAutonomyPolicyCommand(workspaceId, mode, request.BudgetFloorPercent),
            cancellationToken);
        return Map(result);
    }

    /// <summary>
    /// Lê a política de autonomia paga do workspace. Sem linha, devolve o padrão RecommendOnly.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace cliente.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>A política vigente ou o padrão de fábrica.</returns>
    [HttpGet("paid-policy/{workspaceId:guid}")]
    [EndpointSummary("Obtém a política de autonomia paga de um workspace")]
    [ProducesResponseType(typeof(Result<PaidAutonomyPolicyDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<PaidAutonomyPolicyDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<PaidAutonomyPolicyDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<PaidAutonomyPolicyDto>), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<Result<PaidAutonomyPolicyDto>>> GetPaidPolicy(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<PaidAutonomyPolicyDto>.Failure(AgentsErrors.WorkspaceRequired));
        }

        var result = await _sender.SendAsync(new GetPaidAutonomyPolicyQuery(workspaceId), cancellationToken);
        return Map(result);
    }

    /// <summary>
    /// Enfileira uma execução de agente para o workspace informado.
    /// </summary>
    /// <param name="request">Workspace, kind, hash e correlação opcional.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Identificador e status da execução, ou falha de contrato, autorização ou conflito.</returns>
    [HttpPost("runs")]
    [EndpointSummary("Enfileira uma execução de agente")]
    [ProducesResponseType(typeof(Result<EnqueueAgentRunDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<EnqueueAgentRunDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<EnqueueAgentRunDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<EnqueueAgentRunDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<EnqueueAgentRunDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<EnqueueAgentRunDto>), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<Result<EnqueueAgentRunDto>>> EnqueueRun(
        [FromBody] EnqueueAgentRunRequest? request,
        CancellationToken cancellationToken = default)
    {
        if (request is null || request.WorkspaceId == Guid.Empty)
        {
            return BadRequest(Result<EnqueueAgentRunDto>.Failure(AgentsErrors.WorkspaceRequired));
        }

        if (string.IsNullOrWhiteSpace(request.AgentKind)
            || !Enum.TryParse(request.AgentKind, ignoreCase: false, out AgentKind kind)
            || !Enum.IsDefined(kind))
        {
            return BadRequest(Result<EnqueueAgentRunDto>.Failure(AgentsErrors.IdempotencyKeyInvalid));
        }

        if (kind is AgentKind.ImageGeneration or AgentKind.VideoGeneration)
        {
            return BadRequest(Result<EnqueueAgentRunDto>.Failure(AgentsErrors.KindRequiresSocialTrigger));
        }

        var tenantId = _tenants.TenantContext?.TenantId;
        if (tenantId is null || tenantId.Value == Guid.Empty)
        {
            return BadRequest(Result<EnqueueAgentRunDto>.Failure(MessagingErrors.TenantRequired));
        }

        var ceilings = await _sender.SendAsync(new GetTenantAgentUsageCeilingsQuery(tenantId.Value), cancellationToken);
        if (ceilings.IsFailure)
        {
            return Map(Result<EnqueueAgentRunDto>.Failure(ceilings.Error));
        }

        var result = await _sender.SendAsync(
            new EnqueueAgentRunCommand(
                request.WorkspaceId,
                kind,
                request.InputHash,
                request.CorrelationId is null || request.CorrelationId == Guid.Empty
                    ? Guid.NewGuid()
                    : request.CorrelationId.Value,
                ceilings.Value.MonthlyLanguageTokens,
                ceilings.Value.MonthlyImages,
                ceilings.Value.MonthlyVideoSeconds,
                ceilings.Value.MonthlySiteCrawls),
            cancellationToken);

        return Map(result);
    }

    /// <summary>
    /// Lista as execuções do workspace, da mais recente para a mais antiga.
    /// </summary>
    /// <param name="workspaceId">Workspace esperado. Vazio devolve <c>Agents.WorkspaceRequired</c>.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Os snapshots das execuções, ou falha de contrato ou autorização.</returns>
    [HttpGet("runs")]
    [EndpointSummary("Lista as execuções de agente de um workspace")]
    [ProducesResponseType(typeof(Result<IReadOnlyList<AgentRunDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<IReadOnlyList<AgentRunDto>>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<IReadOnlyList<AgentRunDto>>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<IReadOnlyList<AgentRunDto>>), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<Result<IReadOnlyList<AgentRunDto>>>> ListRuns(
        [FromQuery] Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<IReadOnlyList<AgentRunDto>>.Failure(AgentsErrors.WorkspaceRequired));
        }

        var result = await _sender.SendAsync(new ListAgentRunsQuery(workspaceId), cancellationToken);
        return Map(result);
    }

    /// <summary>
    /// Obtém o snapshot de uma execução no workspace informado.
    /// </summary>
    /// <param name="runId">Identificador da execução.</param>
    /// <param name="workspaceId">Workspace esperado. Vazio devolve <c>Agents.WorkspaceRequired</c>.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Status, tentativa, falha estável e referências de entrada e saída, ou falha de contrato ou autorização.</returns>
    [HttpGet("runs/{runId:guid}")]
    [EndpointSummary("Obtém o status de uma execução de agente")]
    [ProducesResponseType(typeof(Result<AgentRunDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<AgentRunDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<AgentRunDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<AgentRunDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<AgentRunDto>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Result<AgentRunDto>>> GetRun(
        Guid runId,
        [FromQuery] Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<AgentRunDto>.Failure(AgentsErrors.WorkspaceRequired));
        }

        if (runId == Guid.Empty)
        {
            return BadRequest(Result<AgentRunDto>.Failure(AgentsErrors.RunNotFound));
        }

        var result = await _sender.SendAsync(new GetAgentRunQuery(runId, workspaceId), cancellationToken);
        return Map(result);
    }

    /// <summary>
    /// Lista as propostas pendentes de aprovação do workspace.
    /// </summary>
    /// <param name="workspaceId">Workspace esperado. Vazio devolve <c>Agents.WorkspaceRequired</c>.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>As pendentes com o JSON do gate, ou falha de contrato ou autorização.</returns>
    [HttpGet("proposals")]
    [EndpointSummary("Lista as propostas pendentes de aprovação de um workspace")]
    [ProducesResponseType(typeof(Result<IReadOnlyList<PendingAgentProposalDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<IReadOnlyList<PendingAgentProposalDto>>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<IReadOnlyList<PendingAgentProposalDto>>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<IReadOnlyList<PendingAgentProposalDto>>), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<Result<IReadOnlyList<PendingAgentProposalDto>>>> ListPendingProposals(
        [FromQuery] Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<IReadOnlyList<PendingAgentProposalDto>>.Failure(AgentsErrors.WorkspaceRequired));
        }

        var result = await _sender.SendAsync(new ListPendingAgentProposalsQuery(workspaceId), cancellationToken);
        return Map(result);
    }

    /// <summary>
    /// Obtém a proposta aprovada vigente do workspace e kind informados.
    /// </summary>
    /// <param name="workspaceId">Workspace esperado. Vazio devolve <c>Agents.WorkspaceRequired</c>.</param>
    /// <param name="agentKind">Nome do enum <see cref="AgentKind"/>, sem ignorar maiúsculas.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>A vigente com o JSON do gate, ou falha de contrato, autorização ou ausência.</returns>
    [HttpGet("proposals/current")]
    [EndpointSummary("Obtém a proposta aprovada vigente de um workspace e kind")]
    [ProducesResponseType(typeof(Result<CurrentApprovedProposalDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<CurrentApprovedProposalDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<CurrentApprovedProposalDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<CurrentApprovedProposalDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<CurrentApprovedProposalDto>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Result<CurrentApprovedProposalDto>>> GetCurrentApprovedProposal(
        [FromQuery] Guid workspaceId,
        [FromQuery] string? agentKind,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<CurrentApprovedProposalDto>.Failure(AgentsErrors.WorkspaceRequired));
        }

        if (string.IsNullOrWhiteSpace(agentKind)
            || !Enum.TryParse(agentKind, ignoreCase: false, out AgentKind kind)
            || !Enum.IsDefined(kind))
        {
            return BadRequest(Result<CurrentApprovedProposalDto>.Failure(AgentsErrors.ProposalInvalid));
        }

        var result = await _sender.SendAsync(new GetCurrentApprovedProposalQuery(workspaceId, kind), cancellationToken);
        return Map(result);
    }

    /// <summary>
    /// Obtém a estratégia digital aprovada vigente do workspace.
    /// </summary>
    /// <param name="workspaceId">Workspace esperado. Vazio devolve <c>Agents.WorkspaceRequired</c>.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O DTO tipado da vigente, ou falha de contrato, autorização ou ausência.</returns>
    [HttpGet("strategy/current")]
    [EndpointSummary("Obtém a estratégia digital aprovada vigente de um workspace")]
    [ProducesResponseType(typeof(Result<CurrentStrategyDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<CurrentStrategyDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<CurrentStrategyDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<CurrentStrategyDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<CurrentStrategyDto>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Result<CurrentStrategyDto>>> GetCurrentStrategy(
        [FromQuery] Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<CurrentStrategyDto>.Failure(AgentsErrors.WorkspaceRequired));
        }

        var result = await _sender.SendAsync(new GetCurrentStrategyQuery(workspaceId), cancellationToken);
        return Map(result);
    }

    /// <summary>
    /// Lista os destinos de handoff elegíveis, bloqueados e stale do workspace.
    /// </summary>
    /// <param name="workspaceId">Workspace esperado. Vazio devolve <c>Agents.WorkspaceRequired</c>.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>As três listas de destinos, ou falha de contrato ou autorização.</returns>
    [HttpGet("handoffs")]
    [EndpointSummary("Lista os destinos de handoff elegíveis, bloqueados e stale de um workspace")]
    [ProducesResponseType(typeof(Result<AgentHandoffsDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<AgentHandoffsDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<AgentHandoffsDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<AgentHandoffsDto>), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<Result<AgentHandoffsDto>>> GetHandoffs(
        [FromQuery] Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<AgentHandoffsDto>.Failure(AgentsErrors.WorkspaceRequired));
        }

        var result = await _sender.SendAsync(new GetAgentHandoffsQuery(workspaceId), cancellationToken);
        return Map(result);
    }

    /// <summary>
    /// Aprova uma proposta pendente. Não publica, não gera mídia e não cria campanha.
    /// </summary>
    /// <param name="id">Identificador da proposta.</param>
    /// <param name="workspaceId">Workspace esperado. Vazio devolve <c>Agents.WorkspaceRequired</c>.</param>
    /// <param name="request">Comentário opcional da aprovação.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>A decisão gravada ou falha de contrato, autorização ou conflito.</returns>
    [HttpPost("proposals/{id:guid}:approve")]
    [EndpointSummary("Aprova uma proposta pendente de agente")]
    [ProducesResponseType(typeof(Result<AgentProposalDecisionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<AgentProposalDecisionDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<AgentProposalDecisionDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<AgentProposalDecisionDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<AgentProposalDecisionDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<AgentProposalDecisionDto>), StatusCodes.Status409Conflict)]
    public Task<ActionResult<Result<AgentProposalDecisionDto>>> ApproveProposal(
        Guid id,
        [FromQuery] Guid workspaceId,
        [FromBody] DecideAgentProposalRequest? request,
        CancellationToken cancellationToken = default) =>
        DecideProposalAsync(id, workspaceId, AgentProposalDecision.Approve, request?.Comment, cancellationToken);

    /// <summary>
    /// Recusa uma proposta pendente. O comentário é obrigatório. Não publica, não gera mídia e não cria campanha.
    /// </summary>
    /// <param name="id">Identificador da proposta.</param>
    /// <param name="workspaceId">Workspace esperado. Vazio devolve <c>Agents.WorkspaceRequired</c>.</param>
    /// <param name="request">Comentário obrigatório da recusa.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>A decisão gravada ou falha de contrato, autorização ou conflito.</returns>
    [HttpPost("proposals/{id:guid}:reject")]
    [EndpointSummary("Recusa uma proposta pendente de agente")]
    [ProducesResponseType(typeof(Result<AgentProposalDecisionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<AgentProposalDecisionDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<AgentProposalDecisionDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<AgentProposalDecisionDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<AgentProposalDecisionDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(Result<AgentProposalDecisionDto>), StatusCodes.Status409Conflict)]
    public Task<ActionResult<Result<AgentProposalDecisionDto>>> RejectProposal(
        Guid id,
        [FromQuery] Guid workspaceId,
        [FromBody] DecideAgentProposalRequest? request,
        CancellationToken cancellationToken = default) =>
        DecideProposalAsync(id, workspaceId, AgentProposalDecision.Reject, request?.Comment, cancellationToken);

    private async Task<ActionResult<Result<AgentProposalDecisionDto>>> DecideProposalAsync(
        Guid proposalId,
        Guid workspaceId,
        AgentProposalDecision decision,
        string? comment,
        CancellationToken cancellationToken)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<AgentProposalDecisionDto>.Failure(AgentsErrors.WorkspaceRequired));
        }

        var result = await _sender.SendAsync(
            new DecideAgentProposalCommand(proposalId, workspaceId, decision, comment),
            cancellationToken);
        if (result.IsSuccess)
        {
            await _decisionAudit.RecordAsync(
                result.Value,
                HttpContext.Connection.RemoteIpAddress?.ToString(),
                cancellationToken);
        }

        return Map(result);
    }

    private static Result<IReadOnlyList<AcquisitionChannel>> ParseChannels(IReadOnlyList<string>? channels)
    {
        if (channels is null)
        {
            return Result<IReadOnlyList<AcquisitionChannel>>.Failure(AgentsErrors.DossierInvalid);
        }

        var parsed = new List<AcquisitionChannel>(channels.Count);
        foreach (var channel in channels)
        {
            if (string.IsNullOrWhiteSpace(channel)
                || !Enum.TryParse(channel, ignoreCase: false, out AcquisitionChannel value)
                || !Enum.IsDefined(value))
            {
                return Result<IReadOnlyList<AcquisitionChannel>>.Failure(AgentsErrors.DossierInvalid);
            }

            parsed.Add(value);
        }

        return Result<IReadOnlyList<AcquisitionChannel>>.Success(parsed);
    }

    private ActionResult<Result<T>> Map<T>(Result<T> result)
    {
        if (result.IsSuccess)
        {
            return Ok(result);
        }

        return result.Error.Type switch
        {
            ErrorType.Unauthorized => Unauthorized(result),
            ErrorType.Forbidden => StatusCode(StatusCodes.Status403Forbidden, result),
            ErrorType.NotFound => NotFound(result),
            ErrorType.Conflict => Conflict(result),
            _ => BadRequest(result)
        };
    }
}
