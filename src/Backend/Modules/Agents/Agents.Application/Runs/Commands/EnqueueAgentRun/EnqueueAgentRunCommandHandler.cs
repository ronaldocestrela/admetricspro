using Agents.Application.Abstractions;
using Agents.Application.Runs.DTOs;
using Agents.Domain;
using Agents.Domain.Runs;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.MultiTenancy;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Application.Runs.Commands.EnqueueAgentRun;

/// <summary>
/// Handler HTTP que delega o enqueue ao serviço interno. Exige <c>agents.runs.write</c> no comando.
/// </summary>
public sealed class EnqueueAgentRunCommandHandler : ICommandHandler<EnqueueAgentRunCommand, EnqueueAgentRunDto>
{
    private readonly IAgentRunEnqueueService _enqueue;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="EnqueueAgentRunCommandHandler"/>.
    /// </summary>
    /// <param name="dossiers">Repositório do dossiê vigente.</param>
    /// <param name="runs">Repositório das execuções.</param>
    /// <param name="handoffs">Repositório dos handoffs vigentes, exigido no social e no pago.</param>
    /// <param name="committer">Commit conjunto da corrida, da outbox e das reservas.</param>
    /// <param name="ledger">Ledger mensal de uso.</param>
    /// <param name="tenants">Tenant do escopo, exigido só quando uma linha nova vai para a outbox.</param>
    /// <param name="messaging">Indica se o broker está ligado. Desligado, a corrida nova executa no processo depois do commit.</param>
    /// <param name="sender">Mediador usado só no ramo in-process, depois do commit.</param>
    /// <param name="clock">Relógio UTC do período civil do ledger.</param>
    /// <param name="features">Política de flags do estúdio e do kind, resolvida pelo host.</param>
    public EnqueueAgentRunCommandHandler(
        IClientDossierRepository dossiers,
        IAgentRunRepository runs,
        IAgentHandoffRepository handoffs,
        IAgentRunEnqueueCommitter committer,
        IAgentUsageLedgerRepository ledger,
        ITenantContextAccessor tenants,
        IMessagingFeatureGate messaging,
        ICommandBus sender,
        TimeProvider clock,
        IAgentsFeaturePolicy features)
    {
        _enqueue = new AgentRunEnqueueService(
            dossiers,
            runs,
            handoffs,
            committer,
            ledger,
            tenants,
            messaging,
            sender,
            clock,
            features);
    }

    /// <inheritdoc />
    public Task<Result<EnqueueAgentRunDto>> Handle(
        EnqueueAgentRunCommand request,
        CancellationToken cancellationToken)
    {
        if (request.Kind is AgentKind.ImageGeneration or AgentKind.VideoGeneration)
        {
            return Task.FromResult(Result<EnqueueAgentRunDto>.Failure(AgentsErrors.KindRequiresSocialTrigger));
        }

        return _enqueue.EnqueueAsync(request, cancellationToken);
    }
}
