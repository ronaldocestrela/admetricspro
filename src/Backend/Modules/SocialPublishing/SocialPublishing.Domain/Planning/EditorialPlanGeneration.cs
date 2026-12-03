using BuildingBlocks.Domain.Abstractions;
using BuildingBlocks.Domain.Primitives;

namespace SocialPublishing.Domain.Planning;

/// <summary>
/// Agregado que registra a materialização idempotente de um plano editorial (chave workspace + intervalo + semente).
/// </summary>
public sealed class EditorialPlanGeneration : AggregateRoot<Guid>
{
    private static readonly HashSet<string> RetriableEmptyPlanErrorCodes = new(StringComparer.Ordinal)
    {
        SocialErrors.AiConfigurationMissing.Code,
        SocialErrors.CopyGenerationFailed.Code,
        SocialErrors.ConnectionRequired.Code,
    };

    private static readonly HashSet<string> RetriableSlotErrorCodes = new(StringComparer.Ordinal)
    {
        SocialErrors.AiConfigurationMissing.Code,
        SocialErrors.CopyGenerationFailed.Code,
        SocialErrors.ConnectionRequired.Code,
        SocialErrors.HashtagPolicyViolated.Code,
        SocialErrors.CopyContainsForbiddenTerm.Code,
        SocialErrors.CaptionTooLong.Code,
    };

    private readonly List<Guid> _createdPostIds = new();
    private readonly List<EditorialPlanFailedSlot> _failedSlots = new();

    private EditorialPlanGeneration(
        Guid id,
        Guid workspaceId,
        DateOnly rangeStart,
        DateOnly rangeEnd,
        int seed,
        EditorialPlanGenerationStatus status,
        EditorialPlanningSource planningSource,
        string? planningRationale,
        DateTime createdAtUtc)
        : base(id)
    {
        WorkspaceId = workspaceId;
        RangeStart = rangeStart;
        RangeEnd = rangeEnd;
        Seed = seed;
        Status = status;
        PlanningSource = planningSource;
        PlanningRationale = planningRationale;
        CreatedAtUtc = createdAtUtc;
    }

    private EditorialPlanGeneration()
        : base(Guid.Empty)
    {
        CreatedAtUtc = DateTime.UtcNow;
    }

    /// <summary>
    /// Obtém o identificador do workspace.
    /// </summary>
    public Guid WorkspaceId { get; private set; }

    /// <summary>
    /// Obtém a data inicial inclusiva do plano.
    /// </summary>
    public DateOnly RangeStart { get; private set; }

    /// <summary>
    /// Obtém a data final inclusiva do plano.
    /// </summary>
    public DateOnly RangeEnd { get; private set; }

    /// <summary>
    /// Obtém a semente determinística do plano.
    /// </summary>
    public int Seed { get; private set; }

    /// <summary>
    /// Obtém o status da materialização.
    /// </summary>
    public EditorialPlanGenerationStatus Status { get; private set; }

    /// <summary>
    /// Obtém o carimbo UTC de criação do registro.
    /// </summary>
    public DateTime CreatedAtUtc { get; private set; }

    /// <summary>
    /// Obtém a origem da grade de slots materializada.
    /// </summary>
    public EditorialPlanningSource PlanningSource { get; private set; }

    /// <summary>
    /// Obtém a justificativa do agente quando <see cref="PlanningSource"/> é <see cref="EditorialPlanningSource.Agent"/>.
    /// </summary>
    public string? PlanningRationale { get; private set; }

    /// <summary>
    /// Obtém os identificadores dos posts criados com sucesso.
    /// </summary>
    public IReadOnlyList<Guid> CreatedPostIds => _createdPostIds.AsReadOnly();

    /// <summary>
    /// Obtém os slots que falharam na materialização.
    /// </summary>
    public IReadOnlyList<EditorialPlanFailedSlot> FailedSlots => _failedSlots.AsReadOnly();

    /// <summary>
    /// Inicia um novo registro de materialização em andamento.
    /// </summary>
    /// <param name="workspaceId">Workspace proprietário.</param>
    /// <param name="rangeStart">Data inicial inclusiva.</param>
    /// <param name="rangeEnd">Data final inclusiva.</param>
    /// <param name="seed">Semente do planner.</param>
    /// <returns>Resultado com o agregado ou erro de validação.</returns>
    public static Result<EditorialPlanGeneration> Start(
        Guid workspaceId,
        DateOnly rangeStart,
        DateOnly rangeEnd,
        int seed)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<EditorialPlanGeneration>.Failure(SocialErrors.WorkspaceRequired);
        }

        if (rangeEnd < rangeStart)
        {
            return Result<EditorialPlanGeneration>.Failure(SocialErrors.PlanRangeInvalid);
        }

        var generation = new EditorialPlanGeneration(
            Guid.NewGuid(),
            workspaceId,
            rangeStart,
            rangeEnd,
            seed,
            EditorialPlanGenerationStatus.InProgress,
            EditorialPlanningSource.Deterministic,
            planningRationale: null,
            DateTime.UtcNow);

        return Result<EditorialPlanGeneration>.Success(generation);
    }

    /// <summary>
    /// Define a origem e a justificativa da grade antes da materialização dos posts.
    /// </summary>
    /// <param name="source">Origem determinística ou agente.</param>
    /// <param name="rationale">Justificativa opcional do agente.</param>
    /// <returns>Resultado da operação.</returns>
    public Result SetPlanningMetadata(EditorialPlanningSource source, string? rationale)
    {
        if (Status != EditorialPlanGenerationStatus.InProgress)
        {
            return Result.Failure(SocialErrors.PlanGenerationInProgress);
        }

        PlanningSource = source;
        PlanningRationale = EditorialPlanProposalGate.TruncateRationale(rationale);
        return Result.Success();
    }

    /// <summary>
    /// Registra um post criado com sucesso para o plano.
    /// </summary>
    /// <param name="postId">Identificador do post persistido.</param>
    /// <returns>Resultado da operação.</returns>
    public Result RecordCreatedPost(Guid postId)
    {
        if (Status != EditorialPlanGenerationStatus.InProgress)
        {
            return Result.Failure(SocialErrors.PlanGenerationInProgress);
        }

        if (postId == Guid.Empty)
        {
            return Result.Failure(SocialErrors.WorkspaceRequired);
        }

        _createdPostIds.Add(postId);
        return Result.Success();
    }

    /// <summary>
    /// Registra a falha de materialização de um slot.
    /// </summary>
    /// <param name="failedSlot">Detalhes do slot e do erro.</param>
    /// <returns>Resultado da operação.</returns>
    public Result RecordFailedSlot(EditorialPlanFailedSlot failedSlot)
    {
        if (Status != EditorialPlanGenerationStatus.InProgress)
        {
            return Result.Failure(SocialErrors.PlanGenerationInProgress);
        }

        _failedSlots.Add(failedSlot);
        return Result.Success();
    }

    /// <summary>
    /// Marca o plano como concluído, habilitando replay idempotente.
    /// </summary>
    /// <returns>Resultado da operação.</returns>
    public Result Complete()
    {
        if (Status != EditorialPlanGenerationStatus.InProgress)
        {
            return Result.Failure(SocialErrors.PlanGenerationInProgress);
        }

        Status = EditorialPlanGenerationStatus.Completed;
        return Result.Success();
    }

    /// <summary>
    /// Indica se o plano concluiu com rascunhos criados e slots falhos elegíveis para nova tentativa.
    /// </summary>
    /// <returns><c>true</c> quando apenas os slots falhos devem ser reprocessados.</returns>
    public bool IsPartialRetriableCompletion() =>
        Status == EditorialPlanGenerationStatus.Completed &&
        _createdPostIds.Count > 0 &&
        _failedSlots.Count > 0 &&
        _failedSlots.All(s => RetriableSlotErrorCodes.Contains(s.ErrorCode));

    /// <summary>
    /// Indica se o plano concluiu sem posts e apenas com falhas retentáveis (IA, configuração ou ausência de conexão).
    /// </summary>
    /// <returns><c>true</c> quando uma nova materialização deve ser permitida.</returns>
    public bool IsRetriableEmptyCompletion() =>
        Status == EditorialPlanGenerationStatus.Completed &&
        _createdPostIds.Count == 0 &&
        _failedSlots.Count > 0 &&
        _failedSlots.All(s => RetriableEmptyPlanErrorCodes.Contains(s.ErrorCode));

    /// <summary>
    /// Reabre materialização após falha total retentável, limpando slots falhos para nova execução.
    /// </summary>
    /// <returns>Resultado da operação.</returns>
    public Result ReopenForRetriableRetry()
    {
        if (!IsRetriableEmptyCompletion())
        {
            return Result.Failure(SocialErrors.PlanGenerationNotRetriable);
        }

        _failedSlots.Clear();
        Status = EditorialPlanGenerationStatus.InProgress;
        return Result.Success();
    }

    /// <summary>
    /// Reabre materialização parcial mantendo rascunhos já criados e limpando a lista de falhas para reprocessamento.
    /// </summary>
    /// <returns>Resultado da operação.</returns>
    public Result ReopenForPartialFailedSlotRetry()
    {
        if (!IsPartialRetriableCompletion())
        {
            return Result.Failure(SocialErrors.PlanGenerationNotRetriable);
        }

        _failedSlots.Clear();
        Status = EditorialPlanGenerationStatus.InProgress;
        return Result.Success();
    }
}
