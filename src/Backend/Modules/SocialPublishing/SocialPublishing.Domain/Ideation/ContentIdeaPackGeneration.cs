using BuildingBlocks.Domain.Abstractions;
using BuildingBlocks.Domain.Primitives;

namespace SocialPublishing.Domain.Ideation;

/// <summary>
/// Pedido de geração de um pacote de ideias. Guarda o intervalo porque a corrida da plataforma só persiste o hash.
/// </summary>
public sealed class ContentIdeaPackGeneration : AggregateRoot<Guid>
{
    private ContentIdeaPackGeneration(
        Guid id,
        Guid workspaceId,
        DateOnly rangeStart,
        DateOnly rangeEnd,
        string timeZoneId,
        int postsPerWeek,
        Guid strategyProposalId,
        DateTime createdAtUtc)
        : base(id)
    {
        WorkspaceId = workspaceId;
        RangeStart = rangeStart;
        RangeEnd = rangeEnd;
        TimeZoneId = timeZoneId;
        PostsPerWeek = postsPerWeek;
        StrategyProposalId = strategyProposalId;
        CreatedAtUtc = createdAtUtc;
    }

    private ContentIdeaPackGeneration()
        : base(Guid.Empty)
    {
        TimeZoneId = string.Empty;
        CreatedAtUtc = DateTime.UtcNow;
    }

    /// <summary>
    /// Obtém o workspace dono.
    /// </summary>
    public Guid WorkspaceId { get; private set; }

    /// <summary>
    /// Obtém a data inicial inclusiva.
    /// </summary>
    public DateOnly RangeStart { get; private set; }

    /// <summary>
    /// Obtém a data final inclusiva.
    /// </summary>
    public DateOnly RangeEnd { get; private set; }

    /// <summary>
    /// Obtém o fuso IANA.
    /// </summary>
    public string TimeZoneId { get; private set; }

    /// <summary>
    /// Obtém o teto semanal de ideias.
    /// </summary>
    public int PostsPerWeek { get; private set; }

    /// <summary>
    /// Obtém a estratégia vigente no aceite.
    /// </summary>
    public Guid StrategyProposalId { get; private set; }

    /// <summary>
    /// Obtém a corrida enfileirada, quando já vinculada.
    /// </summary>
    public Guid? RunId { get; private set; }

    /// <summary>
    /// Obtém o pacote persistido, quando a corrida concluiu.
    /// </summary>
    public Guid? PackId { get; private set; }

    /// <summary>
    /// Obtém o instante UTC de criação.
    /// </summary>
    public DateTime CreatedAtUtc { get; private set; }

    /// <summary>
    /// Cria o pedido de geração.
    /// </summary>
    /// <param name="workspaceId">Workspace dono.</param>
    /// <param name="rangeStart">Início inclusivo.</param>
    /// <param name="rangeEnd">Fim inclusivo.</param>
    /// <param name="timeZoneId">Fuso IANA.</param>
    /// <param name="postsPerWeek">Teto semanal (1–7).</param>
    /// <param name="strategyProposalId">Estratégia vigente.</param>
    /// <returns>Pedido ou erro de validação.</returns>
    public static Result<ContentIdeaPackGeneration> Create(
        Guid workspaceId,
        DateOnly rangeStart,
        DateOnly rangeEnd,
        string timeZoneId,
        int postsPerWeek,
        Guid strategyProposalId)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<ContentIdeaPackGeneration>.Failure(SocialErrors.WorkspaceRequired);
        }

        if (strategyProposalId == Guid.Empty)
        {
            return Result<ContentIdeaPackGeneration>.Failure(SocialErrors.StrategyRequired);
        }

        if (rangeEnd < rangeStart)
        {
            return Result<ContentIdeaPackGeneration>.Failure(SocialErrors.PlanRangeInvalid);
        }

        if (postsPerWeek is < 1 or > 7)
        {
            return Result<ContentIdeaPackGeneration>.Failure(SocialErrors.PostsPerWeekInvalid);
        }

        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            return Result<ContentIdeaPackGeneration>.Failure(SocialErrors.TimeZoneInvalid);
        }

        try
        {
            _ = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId.Trim());
        }
        catch (TimeZoneNotFoundException)
        {
            return Result<ContentIdeaPackGeneration>.Failure(SocialErrors.TimeZoneInvalid);
        }
        catch (InvalidTimeZoneException)
        {
            return Result<ContentIdeaPackGeneration>.Failure(SocialErrors.TimeZoneInvalid);
        }

        return Result<ContentIdeaPackGeneration>.Success(
            new ContentIdeaPackGeneration(
                Guid.NewGuid(),
                workspaceId,
                rangeStart,
                rangeEnd,
                timeZoneId.Trim(),
                postsPerWeek,
                strategyProposalId,
                DateTime.UtcNow));
    }

    /// <summary>
    /// Vincula a corrida da plataforma ao pedido.
    /// </summary>
    /// <param name="runId">Identificador da corrida.</param>
    /// <returns>Sucesso ou <see cref="SocialErrors.IdeaPackInvalid"/>.</returns>
    public Result BindRun(Guid runId)
    {
        if (runId == Guid.Empty)
        {
            return Result.Failure(SocialErrors.IdeaPackInvalid);
        }

        RunId = runId;
        return Result.Success();
    }

    /// <summary>
    /// Vincula o pacote persistido ao pedido.
    /// </summary>
    /// <param name="packId">Identificador do pacote.</param>
    /// <returns>Sucesso ou <see cref="SocialErrors.IdeaPackInvalid"/>.</returns>
    public Result BindPack(Guid packId)
    {
        if (packId == Guid.Empty)
        {
            return Result.Failure(SocialErrors.IdeaPackInvalid);
        }

        PackId = packId;
        return Result.Success();
    }
}
