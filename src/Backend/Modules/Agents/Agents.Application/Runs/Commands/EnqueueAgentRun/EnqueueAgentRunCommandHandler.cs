using Agents.Application.Abstractions;
using Agents.Application.Messaging;
using Agents.Application.Runs.Commands.ExecuteAgentRun;
using Agents.Application.Runs.DTOs;
using Agents.Domain;
using Agents.Domain.Handoffs;
using Agents.Domain.Runs;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Domain.Primitives;
using MediatR;

namespace Agents.Application.Runs.Commands.EnqueueAgentRun;

/// <summary>
/// Enfileira uma execução quando há dossiê vigente, ou devolve a corrida já ativa ou sucedida da mesma chave.
/// Conflito concorrente no commit relê a linha ativa e devolve <c>Agents.RunInProgress</c>.
/// </summary>
public sealed class EnqueueAgentRunCommandHandler : ICommandHandler<EnqueueAgentRunCommand, EnqueueAgentRunDto>
{
    private readonly IClientDossierRepository _dossiers;
    private readonly IAgentRunRepository _runs;
    private readonly IAgentHandoffRepository _handoffs;
    private readonly IAgentRunEnqueueCommitter _committer;
    private readonly ITenantContextAccessor _tenants;
    private readonly IMessagingFeatureGate _messaging;
    private readonly ISender _sender;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="EnqueueAgentRunCommandHandler"/>.
    /// </summary>
    /// <param name="dossiers">Repositório do dossiê vigente.</param>
    /// <param name="runs">Repositório das execuções.</param>
    /// <param name="handoffs">Repositório dos handoffs vigentes, exigido no social e no pago.</param>
    /// <param name="committer">Commit conjunto da corrida e da outbox.</param>
    /// <param name="tenants">Tenant do escopo, exigido só quando uma linha nova vai para a outbox.</param>
    /// <param name="messaging">Indica se o broker está ligado. Desligado, a corrida nova executa no processo depois do commit.</param>
    /// <param name="sender">Mediador usado só no ramo in-process, depois do commit.</param>
    public EnqueueAgentRunCommandHandler(
        IClientDossierRepository dossiers,
        IAgentRunRepository runs,
        IAgentHandoffRepository handoffs,
        IAgentRunEnqueueCommitter committer,
        ITenantContextAccessor tenants,
        IMessagingFeatureGate messaging,
        ISender sender)
    {
        _dossiers = dossiers ?? throw new ArgumentNullException(nameof(dossiers));
        _runs = runs ?? throw new ArgumentNullException(nameof(runs));
        _handoffs = handoffs ?? throw new ArgumentNullException(nameof(handoffs));
        _committer = committer ?? throw new ArgumentNullException(nameof(committer));
        _tenants = tenants ?? throw new ArgumentNullException(nameof(tenants));
        _messaging = messaging ?? throw new ArgumentNullException(nameof(messaging));
        _sender = sender ?? throw new ArgumentNullException(nameof(sender));
    }

    /// <inheritdoc />
    public async Task<Result<EnqueueAgentRunDto>> Handle(
        EnqueueAgentRunCommand request,
        CancellationToken cancellationToken)
    {
        if (request.WorkspaceId == Guid.Empty)
        {
            return Result<EnqueueAgentRunDto>.Failure(AgentsErrors.WorkspaceRequired);
        }

        var keyResult = AgentRunIdempotencyKey.Create(request.WorkspaceId, request.Kind, request.InputHash);
        if (keyResult.IsFailure)
        {
            return Result<EnqueueAgentRunDto>.Failure(keyResult.Error);
        }

        var latest = await _runs.GetLatestByIdempotencyKeyAsync(
            request.WorkspaceId,
            request.Kind,
            keyResult.Value,
            cancellationToken);

        if (latest is { Status: AgentRunStatus.Queued or AgentRunStatus.Running })
        {
            return Result<EnqueueAgentRunDto>.Failure(AgentsErrors.RunInProgress(latest.Id));
        }

        if (latest is { Status: AgentRunStatus.Succeeded })
        {
            return Result<EnqueueAgentRunDto>.Success(ToDto(latest));
        }

        var dossier = await _dossiers.GetCurrentByWorkspaceAsync(request.WorkspaceId, cancellationToken);
        if (dossier is null)
        {
            return Result<EnqueueAgentRunDto>.Failure(AgentsErrors.DossierNotFound);
        }

        if (StrategyHandoffEligibility.RequiresCurrentHandoff(request.Kind))
        {
            var handoff = await _handoffs.GetCurrentByWorkspaceAndDestinationAsync(
                request.WorkspaceId,
                request.Kind,
                cancellationToken);
            if (handoff is null)
            {
                return Result<EnqueueAgentRunDto>.Failure(AgentsErrors.HandoffStale);
            }
        }

        var tenantId = _tenants.TenantContext?.TenantId;
        if (tenantId is null || tenantId.Value == Guid.Empty)
        {
            return Result<EnqueueAgentRunDto>.Failure(MessagingErrors.TenantRequired);
        }

        var attempt = latest is null ? 1 : latest.Attempt + 1;
        var queued = AgentRun.Queue(
            request.WorkspaceId,
            request.Kind,
            keyResult.Value,
            request.CorrelationId,
            attempt);
        if (queued.IsFailure)
        {
            return Result<EnqueueAgentRunDto>.Failure(queued.Error);
        }

        var outbox = AgentRunRequestedOutboxFactory.Create(tenantId.Value, queued.Value, DateTime.UtcNow);
        if (outbox.IsFailure)
        {
            return Result<EnqueueAgentRunDto>.Failure(outbox.Error);
        }

        var committed = await _committer.CommitQueuedAsync(queued.Value, outbox.Value, cancellationToken);
        if (committed.IsFailure)
        {
            var latestAfterConflict = await _runs.GetLatestByIdempotencyKeyAsync(
                request.WorkspaceId,
                request.Kind,
                keyResult.Value,
                cancellationToken);
            if (latestAfterConflict is { Status: AgentRunStatus.Queued or AgentRunStatus.Running })
            {
                return Result<EnqueueAgentRunDto>.Failure(AgentsErrors.RunInProgress(latestAfterConflict.Id));
            }

            if (latestAfterConflict is { Status: AgentRunStatus.Succeeded })
            {
                return Result<EnqueueAgentRunDto>.Success(ToDto(latestAfterConflict));
            }

            return Result<EnqueueAgentRunDto>.Failure(committed.Error);
        }

        if (_messaging.IsEnabled)
        {
            return Result<EnqueueAgentRunDto>.Success(ToDto(queued.Value));
        }

        var executed = await _sender.Send(new ExecuteAgentRunCommand(queued.Value.Id), cancellationToken);
        if (executed.IsFailure)
        {
            return Result<EnqueueAgentRunDto>.Failure(executed.Error);
        }

        var refreshed = await _runs.GetByIdAsync(queued.Value.Id, cancellationToken);
        return Result<EnqueueAgentRunDto>.Success(ToDto(refreshed ?? queued.Value));
    }

    private static EnqueueAgentRunDto ToDto(AgentRun run) => new(run.Id, run.Status, run.Attempt);
}
