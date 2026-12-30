using BuildingBlocks.Domain.Abstractions;
using BuildingBlocks.Domain.Primitives;

namespace SocialPublishing.Domain.Ideation;

/// <summary>
/// Pacote de ideias de conteúdo. É a unidade de decisão da agência e do cliente.
/// </summary>
public sealed class ContentIdeaPack : AggregateRoot<Guid>
{
    private readonly List<ContentIdea> _ideas = [];

    private ContentIdeaPack(
        Guid id,
        Guid workspaceId,
        Guid generationId,
        Guid runId,
        Guid strategyProposalId,
        DateOnly rangeStart,
        DateOnly rangeEnd,
        string timeZoneId,
        int postsPerWeek,
        ContentIdeaPackStatus status,
        DateTime createdAtUtc)
        : base(id)
    {
        WorkspaceId = workspaceId;
        GenerationId = generationId;
        RunId = runId;
        StrategyProposalId = strategyProposalId;
        RangeStart = rangeStart;
        RangeEnd = rangeEnd;
        TimeZoneId = timeZoneId;
        PostsPerWeek = postsPerWeek;
        Status = status;
        CreatedAtUtc = createdAtUtc;
    }

    private ContentIdeaPack()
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
    /// Obtém o pedido de geração que originou o pacote.
    /// </summary>
    public Guid GenerationId { get; private set; }

    /// <summary>
    /// Obtém a corrida <c>SocialIdeation</c> que produziu o pacote.
    /// </summary>
    public Guid RunId { get; private set; }

    /// <summary>
    /// Obtém a estratégia vigente citada pelas ideias.
    /// </summary>
    public Guid StrategyProposalId { get; private set; }

    /// <summary>
    /// Obtém a data inicial inclusiva do intervalo.
    /// </summary>
    public DateOnly RangeStart { get; private set; }

    /// <summary>
    /// Obtém a data final inclusiva do intervalo.
    /// </summary>
    public DateOnly RangeEnd { get; private set; }

    /// <summary>
    /// Obtém o fuso IANA do workspace.
    /// </summary>
    public string TimeZoneId { get; private set; }

    /// <summary>
    /// Obtém o teto de ideias por semana ISO.
    /// </summary>
    public int PostsPerWeek { get; private set; }

    /// <summary>
    /// Obtém o status do pacote.
    /// </summary>
    public ContentIdeaPackStatus Status { get; private set; }

    /// <summary>
    /// Obtém o instante UTC de criação.
    /// </summary>
    public DateTime CreatedAtUtc { get; private set; }

    /// <summary>
    /// Obtém as ideias do pacote, inclusive as dropadas.
    /// </summary>
    public IReadOnlyList<ContentIdea> Ideas => _ideas.AsReadOnly();

    /// <summary>
    /// Cria um pacote em <see cref="ContentIdeaPackStatus.Proposed"/>.
    /// </summary>
    /// <param name="workspaceId">Workspace dono.</param>
    /// <param name="generationId">Pedido de geração.</param>
    /// <param name="runId">Corrida da plataforma.</param>
    /// <param name="strategyProposalId">Estratégia vigente.</param>
    /// <param name="rangeStart">Início inclusivo.</param>
    /// <param name="rangeEnd">Fim inclusivo.</param>
    /// <param name="timeZoneId">Fuso IANA.</param>
    /// <param name="postsPerWeek">Teto semanal.</param>
    /// <param name="ideas">Ideias já aceitas pelo gate.</param>
    /// <returns>Pacote proposto ou <see cref="SocialErrors.IdeaPackInvalid"/>.</returns>
    public static Result<ContentIdeaPack> CreateProposed(
        Guid workspaceId,
        Guid generationId,
        Guid runId,
        Guid strategyProposalId,
        DateOnly rangeStart,
        DateOnly rangeEnd,
        string timeZoneId,
        int postsPerWeek,
        IReadOnlyList<ContentIdea> ideas)
    {
        if (workspaceId == Guid.Empty
            || generationId == Guid.Empty
            || runId == Guid.Empty
            || strategyProposalId == Guid.Empty
            || rangeEnd < rangeStart
            || string.IsNullOrWhiteSpace(timeZoneId)
            || postsPerWeek is < 1 or > 7
            || ideas.Count == 0)
        {
            return Result<ContentIdeaPack>.Failure(SocialErrors.IdeaPackInvalid);
        }

        var pack = new ContentIdeaPack(
            Guid.NewGuid(),
            workspaceId,
            generationId,
            runId,
            strategyProposalId,
            rangeStart,
            rangeEnd,
            timeZoneId.Trim(),
            postsPerWeek,
            ContentIdeaPackStatus.Proposed,
            DateTime.UtcNow);

        foreach (var idea in ideas)
        {
            idea.AttachToPack(pack.Id);
            pack._ideas.Add(idea);
        }

        return Result<ContentIdeaPack>.Success(pack);
    }
}
