using Agents.Domain.Dossiers;
using Agents.Domain.Proposals;
using Agents.Domain.Runs;
using Agents.Domain.Strategy;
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
    /// Abre os handoffs vigentes da estratégia aprovada, conforme o dossiê e o papel de cada canal no mix.
    /// </summary>
    /// <param name="strategy">Proposta de origem. Precisa estar <see cref="ProposalStatus.Approved"/> e ser <see cref="AgentKind.Strategist"/>.</param>
    /// <param name="dossier">Dossiê vigente do mesmo workspace.</param>
    /// <param name="createdAtUtc">Instante UTC da abertura.</param>
    /// <returns>
    /// Os handoffs, <see cref="AgentsErrors.ApprovalRequired"/> se a origem não autoriza,
    /// <see cref="AgentsErrors.DossierNotFound"/> se o dossiê não pertence ao workspace,
    /// ou a falha de <see cref="DigitalStrategyDocument.Create"/> se o JSON não é <c>agents.strategy.v1</c>.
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

        var document = DigitalStrategyDocument.Create(strategy.PayloadJson);
        if (document.IsFailure)
        {
            return Result<IReadOnlyList<AgentHandoff>>.Failure(document.Error);
        }

        var destinations = StrategyHandoffEligibility.Resolve(dossier, document.Value);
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
    /// Abre handoffs de mídia a partir de um pacote de ideias aprovado. Não enfileira corrida.
    /// </summary>
    /// <param name="workspaceId">Workspace dono.</param>
    /// <param name="sourceProposalId">Proposta da corrida de ideação, ou o identificador do pacote.</param>
    /// <param name="includeImage">Há ideia ativa de imagem, carrossel ou Story estático.</param>
    /// <param name="includeVideo">Há ideia ativa de Reel, TikTok ou Story em vídeo.</param>
    /// <param name="createdAtUtc">Instante UTC da abertura.</param>
    /// <returns>Os handoffs a persistir.</returns>
    public static Result<IReadOnlyList<AgentHandoff>> OpenFromApprovedIdeaPack(
        Guid workspaceId,
        Guid sourceProposalId,
        bool includeImage,
        bool includeVideo,
        DateTime createdAtUtc)
    {
        if (workspaceId == Guid.Empty || sourceProposalId == Guid.Empty)
        {
            return Result<IReadOnlyList<AgentHandoff>>.Failure(AgentsErrors.WorkspaceRequired);
        }

        var handoffs = new List<AgentHandoff>();
        if (includeImage)
        {
            var image = Open(workspaceId, sourceProposalId, AgentKind.SocialIdeation, AgentKind.ImageGeneration, createdAtUtc);
            if (image.IsFailure)
            {
                return Result<IReadOnlyList<AgentHandoff>>.Failure(image.Error);
            }

            handoffs.Add(image.Value);
        }

        if (includeVideo)
        {
            var video = Open(workspaceId, sourceProposalId, AgentKind.SocialIdeation, AgentKind.VideoGeneration, createdAtUtc);
            if (video.IsFailure)
            {
                return Result<IReadOnlyList<AgentHandoff>>.Failure(video.Error);
            }

            handoffs.Add(video.Value);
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
