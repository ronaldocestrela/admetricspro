using BuildingBlocks.Domain.Abstractions;

namespace Agents.Domain.Proposals;

/// <summary>
/// Decisão humana registrada sobre uma proposta pendente.
/// </summary>
public sealed class ApprovalDecision : Entity<Guid>
{
    private ApprovalDecision(
        Guid id,
        Guid proposalId,
        Guid decidedByUserId,
        DateTime decidedAtUtc,
        string? comment)
        : base(id)
    {
        ProposalId = proposalId;
        DecidedByUserId = decidedByUserId;
        DecidedAtUtc = decidedAtUtc;
        Comment = comment;
    }

    private ApprovalDecision()
        : base(Guid.Empty)
    {
    }

    /// <summary>
    /// Obtém o identificador da proposta decidida.
    /// </summary>
    public Guid ProposalId { get; private set; }

    /// <summary>
    /// Obtém o usuário que decidiu.
    /// </summary>
    public Guid DecidedByUserId { get; private set; }

    /// <summary>
    /// Obtém o instante UTC da decisão.
    /// </summary>
    public DateTime DecidedAtUtc { get; private set; }

    /// <summary>
    /// Teto de caracteres do comentário, alinhado à coluna <c>nvarchar(2000)</c>.
    /// </summary>
    public const int CommentMaxLength = 2000;

    /// <summary>
    /// Obtém o comentário aparado. Nulo quando a aprovação não trouxe texto.
    /// </summary>
    public string? Comment { get; private set; }

    /// <summary>
    /// Registra a decisão ligada à proposta. O comentário já chega aparado pelo agregado.
    /// </summary>
    /// <param name="proposalId">Identificador da proposta.</param>
    /// <param name="decidedByUserId">Usuário que decidiu.</param>
    /// <param name="decidedAtUtc">Instante UTC da decisão.</param>
    /// <param name="comment">Comentário aparado, ou nulo.</param>
    /// <returns>A decisão criada.</returns>
    internal static ApprovalDecision Record(
        Guid proposalId,
        Guid decidedByUserId,
        DateTime decidedAtUtc,
        string? comment)
    {
        return new ApprovalDecision(Guid.NewGuid(), proposalId, decidedByUserId, decidedAtUtc, comment);
    }
}
