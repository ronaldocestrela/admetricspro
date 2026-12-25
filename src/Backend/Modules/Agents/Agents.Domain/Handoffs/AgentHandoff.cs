using Agents.Domain.Dossiers;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;
using BuildingBlocks.Domain.Abstractions;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Domain.Handoffs;

/// <summary>
/// Registro de que uma proposta aprovada autoriza o próximo agente. O handoff não enfileira a corrida destino.
/// </summary>
public sealed class AgentHandoff : AggregateRoot<Guid>
{
    private AgentHandoff(
        Guid id,
        Guid workspaceId,
        Guid sourceProposalId,
        AgentKind sourceKind,
        AgentKind destinationKind,
        HandoffStatus status,
        DateTime createdAtUtc)
        : base(id)
    {
        WorkspaceId = workspaceId;
        SourceProposalId = sourceProposalId;
        SourceKind = sourceKind;
        DestinationKind = destinationKind;
        Status = status;
        CreatedAtUtc = createdAtUtc;
    }

    private AgentHandoff()
        : base(Guid.Empty)
    {
        CreatedAtUtc = DateTime.UtcNow;
    }

    /// <summary>
    /// Obtém o identificador do workspace.
    /// </summary>
    public Guid WorkspaceId { get; private set; }

    /// <summary>
    /// Obtém a proposta aprovada que originou o handoff.
    /// </summary>
    public Guid SourceProposalId { get; private set; }

    /// <summary>
    /// Obtém o kind da proposta de origem.
    /// </summary>
    public AgentKind SourceKind { get; private set; }

    /// <summary>
    /// Obtém o kind do agente autorizado a enfileirar.
    /// </summary>
    public AgentKind DestinationKind { get; private set; }

    /// <summary>
    /// Obtém a situação atual do handoff.
    /// </summary>
    public HandoffStatus Status { get; private set; }

    /// <summary>
    /// Obtém o instante UTC em que o handoff foi aberto.
    /// </summary>
    public DateTime CreatedAtUtc { get; private set; }

    /// <summary>
    /// Abre um handoff vigente para o destino informado.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace.</param>
    /// <param name="sourceProposalId">Proposta de origem.</param>
    /// <param name="sourceKind">Kind da proposta de origem.</param>
    /// <param name="destinationKind">Kind autorizado.</param>
    /// <param name="createdAtUtc">Instante UTC da abertura.</param>
    /// <returns>O handoff criado ou <see cref="AgentsErrors.WorkspaceRequired"/>.</returns>
    public static Result<AgentHandoff> Open(
        Guid workspaceId,
        Guid sourceProposalId,
        AgentKind sourceKind,
        AgentKind destinationKind,
        DateTime createdAtUtc)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<AgentHandoff>.Failure(AgentsErrors.WorkspaceRequired);
        }

        var handoff = new AgentHandoff(
            Guid.NewGuid(),
            workspaceId,
            sourceProposalId,
            sourceKind,
            destinationKind,
            HandoffStatus.Current,
            createdAtUtc);

        return Result<AgentHandoff>.Success(handoff);
    }

    /// <summary>
    /// Abre os handoffs vigentes da estratégia aprovada, conforme os canais do dossiê.
    /// </summary>
    /// <param name="strategy">Proposta de origem. Precisa estar <see cref="ProposalStatus.Approved"/> e ser <see cref="AgentKind.Strategist"/>.</param>
    /// <param name="dossier">Dossiê vigente do mesmo workspace.</param>
    /// <param name="createdAtUtc">Instante UTC da abertura.</param>
    /// <returns>
    /// Os handoffs, <see cref="AgentsErrors.ApprovalRequired"/> se a origem não autoriza,
    /// ou <see cref="AgentsErrors.DossierNotFound"/> se o dossiê não pertence ao workspace.
    /// </returns>
    public static Result<IReadOnlyList<AgentHandoff>> OpenFromApprovedStrategy(
        AgentProposal strategy,
        ClientDossier dossier,
        DateTime createdAtUtc)
    {
        ArgumentNullException.ThrowIfNull(strategy);
        ArgumentNullException.ThrowIfNull(dossier);

        if (strategy.WorkspaceId == Guid.Empty)
        {
            return Result<IReadOnlyList<AgentHandoff>>.Failure(AgentsErrors.WorkspaceRequired);
        }

        if (strategy.Kind != AgentKind.Strategist || strategy.Status != ProposalStatus.Approved)
        {
            return Result<IReadOnlyList<AgentHandoff>>.Failure(AgentsErrors.ApprovalRequired);
        }

        if (dossier.WorkspaceId != strategy.WorkspaceId || dossier.Status != DossierStatus.Current)
        {
            return Result<IReadOnlyList<AgentHandoff>>.Failure(AgentsErrors.DossierNotFound);
        }

        var destinations = StrategyHandoffEligibility.Resolve(dossier);
        var handoffs = new List<AgentHandoff>(destinations.Count);
        foreach (var destination in destinations)
        {
            var opened = Open(
                strategy.WorkspaceId,
                strategy.Id,
                strategy.Kind,
                destination,
                createdAtUtc);
            if (opened.IsFailure)
            {
                return Result<IReadOnlyList<AgentHandoff>>.Failure(opened.Error);
            }

            handoffs.Add(opened.Value);
        }

        return Result<IReadOnlyList<AgentHandoff>>.Success(handoffs);
    }

    /// <summary>
    /// Marca o handoff como <see cref="HandoffStatus.Stale"/>. A segunda chamada é idempotente.
    /// </summary>
    /// <returns>Sucesso. O status permanece <see cref="HandoffStatus.Stale"/> se já estava obsoleto.</returns>
    public Result MarkStale()
    {
        Status = HandoffStatus.Stale;
        return Result.Success();
    }
}
