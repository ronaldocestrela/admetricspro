using BuildingBlocks.Domain.Abstractions;
using BuildingBlocks.Domain.Primitives;
using SocialPublishing.Domain;

namespace SocialPublishing.Domain.Ideation;

/// <summary>
/// Snapshot idempotente da materialização de um <see cref="ContentIdeaPack"/> aprovado.
/// </summary>
public sealed class ContentIdeaPackMaterialization : AggregateRoot<Guid>
{
    private static readonly HashSet<string> RetriableErrorCodes = new(StringComparer.Ordinal)
    {
        SocialErrors.AiConfigurationMissing.Code,
        SocialErrors.CopyGenerationFailed.Code,
        SocialErrors.ConnectionRequired.Code,
        SocialErrors.HashtagPolicyViolated.Code,
        SocialErrors.CopyContainsForbiddenTerm.Code,
        SocialErrors.CaptionTooLong.Code,
    };

    private readonly List<Guid> _createdPostIds = [];
    private readonly List<ContentIdeaPackFailedIdea> _failedIdeas = [];

    private ContentIdeaPackMaterialization(
        Guid id,
        Guid packId,
        Guid workspaceId,
        DateTime createdAtUtc)
        : base(id)
    {
        PackId = packId;
        WorkspaceId = workspaceId;
        CreatedAtUtc = createdAtUtc;
    }

    private ContentIdeaPackMaterialization()
        : base(Guid.Empty)
    {
        CreatedAtUtc = DateTime.UtcNow;
    }

    /// <summary>
    /// Obtém o pacote materializado.
    /// </summary>
    public Guid PackId { get; private set; }

    /// <summary>
    /// Obtém o workspace dono.
    /// </summary>
    public Guid WorkspaceId { get; private set; }

    /// <summary>
    /// Obtém o instante UTC de criação.
    /// </summary>
    public DateTime CreatedAtUtc { get; private set; }

    /// <summary>
    /// Obtém os posts criados com sucesso.
    /// </summary>
    public IReadOnlyList<Guid> CreatedPostIds => _createdPostIds.AsReadOnly();

    /// <summary>
    /// Obtém as ideias que falharam na última tentativa.
    /// </summary>
    public IReadOnlyList<ContentIdeaPackFailedIdea> FailedIdeas => _failedIdeas.AsReadOnly();

    /// <summary>
    /// Inicia o snapshot de materialização do pacote.
    /// </summary>
    /// <param name="packId">Pacote aprovado.</param>
    /// <param name="workspaceId">Workspace dono.</param>
    /// <returns>Snapshot ou falha de validação.</returns>
    public static Result<ContentIdeaPackMaterialization> Start(Guid packId, Guid workspaceId)
    {
        if (packId == Guid.Empty || workspaceId == Guid.Empty)
        {
            return Result<ContentIdeaPackMaterialization>.Failure(SocialErrors.IdeaPackNotFound);
        }

        return Result<ContentIdeaPackMaterialization>.Success(
            new ContentIdeaPackMaterialization(Guid.NewGuid(), packId, workspaceId, DateTime.UtcNow));
    }

    /// <summary>
    /// Registra um post criado para uma ideia.
    /// </summary>
    /// <param name="postId">Identificador do post.</param>
    public void RecordCreatedPost(Guid postId)
    {
        if (postId != Guid.Empty && !_createdPostIds.Contains(postId))
        {
            _createdPostIds.Add(postId);
        }
    }

    /// <summary>
    /// Substitui a lista de falhas da tentativa corrente.
    /// </summary>
    /// <param name="failedIdeas">Ideias que falharam.</param>
    public void ReplaceFailedIdeas(IReadOnlyList<ContentIdeaPackFailedIdea> failedIdeas)
    {
        _failedIdeas.Clear();
        _failedIdeas.AddRange(failedIdeas);
    }

    /// <summary>
    /// Indica se ainda há falhas retentáveis.
    /// </summary>
    public bool HasRetriableFailures =>
        _failedIdeas.Any(item => RetriableErrorCodes.Contains(item.ErrorCode));
}
