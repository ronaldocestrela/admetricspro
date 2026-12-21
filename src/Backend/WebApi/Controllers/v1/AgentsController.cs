using Agents.Application.Dossiers.Commands.UpsertClientDossier;
using Agents.Application.Dossiers.DTOs;
using Agents.Application.Dossiers.Queries.GetClientDossier;
using Agents.Application.Runs.Commands.EnqueueAgentRun;
using Agents.Application.Runs.DTOs;
using Agents.Application.Runs.Queries.GetAgentRun;
using Agents.Application.Status.DTOs;
using Agents.Application.Status.Queries.GetAgentsModuleStatus;
using Agents.Domain;
using Agents.Domain.Dossiers;
using Agents.Domain.Runs;
using BuildingBlocks.Domain.Primitives;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace WebApi.Controllers.v1;

/// <summary>
/// Controlador HTTP do bounded context Agents (plataforma dos agentes).
/// </summary>
[Authorize(AuthenticationSchemes = "Tenant")]
[ApiController]
[Route("api/v1/agents")]
public sealed class AgentsController : ControllerBase
{
    private readonly ISender _sender;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AgentsController"/>.
    /// </summary>
    /// <param name="sender">Mediador in-memory MediatR.</param>
    public AgentsController(ISender sender)
    {
        _sender = sender ?? throw new ArgumentNullException(nameof(sender));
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
        var result = await _sender.Send(new GetAgentsModuleStatusQuery(workspaceId), cancellationToken);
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

        var result = await _sender.Send(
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
                request.Restrictions?.DisallowedClaims),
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

        var result = await _sender.Send(new GetClientDossierQuery(workspaceId), cancellationToken);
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

        var result = await _sender.Send(
            new EnqueueAgentRunCommand(
                request.WorkspaceId,
                kind,
                request.InputHash,
                request.CorrelationId is null || request.CorrelationId == Guid.Empty
                    ? Guid.NewGuid()
                    : request.CorrelationId.Value),
            cancellationToken);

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

        var result = await _sender.Send(new GetAgentRunQuery(runId, workspaceId), cancellationToken);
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
