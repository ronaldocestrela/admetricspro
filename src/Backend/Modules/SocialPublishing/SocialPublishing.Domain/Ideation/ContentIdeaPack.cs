using BuildingBlocks.Domain.Abstractions;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Domain;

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
    /// Obtém o comentário do cliente na recusa ou no pedido de ajuste.
    /// </summary>
    public string? ClientApprovalComment { get; private set; }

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

    /// <summary>
    /// Indica se a agência ainda pode editar ou dropar ideias.
    /// </summary>
    public bool CanRevise =>
        Status is ContentIdeaPackStatus.Proposed or ContentIdeaPackStatus.ChangesRequested;

    /// <summary>
    /// Revisa gancho, roteiro e direção visual de uma ideia enquanto o pacote estiver editável.
    /// </summary>
    /// <param name="ideaId">Identificador da ideia.</param>
    /// <param name="hook">Novo gancho.</param>
    /// <param name="angle">Novo ângulo.</param>
    /// <param name="cta">Novo CTA.</param>
    /// <param name="visualDirection">Nova direção visual.</param>
    /// <param name="scenes">Novo roteiro.</param>
    /// <param name="slides">Novos slides.</param>
    /// <param name="forbiddenTerms">Termos proibidos.</param>
    /// <returns>Sucesso, <see cref="SocialErrors.InvalidTransition"/> ou <see cref="SocialErrors.IdeaPackInvalid"/>.</returns>
    public Result ReviseIdea(
        Guid ideaId,
        string hook,
        string angle,
        string cta,
        string? visualDirection,
        IReadOnlyList<ContentIdeaScene>? scenes,
        IReadOnlyList<ContentIdeaSlide>? slides,
        IReadOnlyCollection<string> forbiddenTerms)
    {
        if (!CanRevise)
        {
            return Result.Failure(SocialErrors.InvalidTransition);
        }

        var idea = _ideas.FirstOrDefault(item => item.Id == ideaId);
        if (idea is null)
        {
            return Result.Failure(SocialErrors.IdeaPackNotFound);
        }

        return idea.Revise(hook, angle, cta, visualDirection, scenes, slides, forbiddenTerms);
    }

    /// <summary>
    /// Marca uma ideia como dropada. A revalidação de quotas fica no gate, chamado pelo handler.
    /// </summary>
    /// <param name="ideaId">Identificador da ideia.</param>
    /// <returns>Sucesso ou <see cref="SocialErrors.InvalidTransition"/>.</returns>
    public Result DropIdea(Guid ideaId)
    {
        if (!CanRevise)
        {
            return Result.Failure(SocialErrors.InvalidTransition);
        }

        var idea = _ideas.FirstOrDefault(item => item.Id == ideaId);
        if (idea is null)
        {
            return Result.Failure(SocialErrors.IdeaPackNotFound);
        }

        idea.MarkDropped();
        return Result.Success();
    }

    /// <summary>
    /// Restaura uma ideia dropada.
    /// </summary>
    /// <param name="ideaId">Identificador da ideia.</param>
    /// <returns>Sucesso ou falha de transição.</returns>
    public Result RestoreIdea(Guid ideaId)
    {
        if (!CanRevise)
        {
            return Result.Failure(SocialErrors.InvalidTransition);
        }

        var idea = _ideas.FirstOrDefault(item => item.Id == ideaId);
        if (idea is null)
        {
            return Result.Failure(SocialErrors.IdeaPackNotFound);
        }

        idea.Restore();
        return Result.Success();
    }

    /// <summary>
    /// Envia o pacote ao cliente. Exige ao menos uma ideia não dropada.
    /// </summary>
    /// <returns>Sucesso, <see cref="SocialErrors.IdeaPackInvalid"/> ou <see cref="SocialErrors.InvalidTransition"/>.</returns>
    public Result SubmitForApproval()
    {
        if (Status is not (ContentIdeaPackStatus.Proposed or ContentIdeaPackStatus.ChangesRequested))
        {
            return Result.Failure(SocialErrors.InvalidTransition);
        }

        if (_ideas.All(idea => idea.Dropped))
        {
            return Result.Failure(SocialErrors.IdeaPackInvalid);
        }

        Status = ContentIdeaPackStatus.PendingApproval;
        return Result.Success();
    }

    /// <summary>
    /// Aprova o pacote pendente.
    /// </summary>
    /// <returns>Sucesso ou <see cref="SocialErrors.InvalidTransition"/>.</returns>
    public Result Approve()
    {
        if (Status != ContentIdeaPackStatus.PendingApproval)
        {
            return Result.Failure(SocialErrors.InvalidTransition);
        }

        Status = ContentIdeaPackStatus.Approved;
        ClientApprovalComment = null;
        return Result.Success();
    }

    /// <summary>
    /// Recusa o pacote. Comentário obrigatório.
    /// </summary>
    /// <param name="comment">Motivo da recusa.</param>
    /// <returns>Sucesso ou falha de validação/transição.</returns>
    public Result Reject(string? comment)
    {
        var commentResult = NormalizeRequiredComment(comment);
        if (commentResult.IsFailure)
        {
            return commentResult;
        }

        if (Status != ContentIdeaPackStatus.PendingApproval)
        {
            return Result.Failure(SocialErrors.InvalidTransition);
        }

        Status = ContentIdeaPackStatus.Rejected;
        ClientApprovalComment = commentResult.Value;
        return Result.Success();
    }

    /// <summary>
    /// Devolve o pacote à agência para ajuste. Comentário obrigatório.
    /// </summary>
    /// <param name="comment">Pedido de ajuste.</param>
    /// <returns>Sucesso ou falha de validação/transição.</returns>
    public Result RequestChanges(string? comment)
    {
        var commentResult = NormalizeRequiredComment(comment);
        if (commentResult.IsFailure)
        {
            return commentResult;
        }

        if (Status != ContentIdeaPackStatus.PendingApproval)
        {
            return Result.Failure(SocialErrors.InvalidTransition);
        }

        Status = ContentIdeaPackStatus.ChangesRequested;
        ClientApprovalComment = commentResult.Value;
        return Result.Success();
    }

    /// <summary>
    /// Ideias que seguem no pacote para portal e materialização.
    /// </summary>
    public IReadOnlyList<ContentIdea> ActiveIdeas => _ideas.Where(idea => !idea.Dropped).ToList();

    private static Result<string> NormalizeRequiredComment(string? comment)
    {
        if (string.IsNullOrWhiteSpace(comment))
        {
            return Result<string>.Failure(SocialErrors.ApprovalCommentRequired);
        }

        var trimmed = comment.Trim();
        if (trimmed.Length > 2000)
        {
            return Result<string>.Failure(
                Error.Validation("Social.ApprovalCommentTooLong", "O comentário de aprovação excede 2000 caracteres."));
        }

        return Result<string>.Success(trimmed);
    }
}
