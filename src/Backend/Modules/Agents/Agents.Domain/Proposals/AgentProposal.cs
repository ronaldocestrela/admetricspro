using Agents.Domain;
using Agents.Domain.Runs;
using BuildingBlocks.Domain.Abstractions;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Domain.Proposals;

/// <summary>
/// Proposta versionada produzida por uma execução. O payload permanece JSON opaco no agregado; o gate da Application recusa vazio antes da fábrica.
/// </summary>
public sealed class AgentProposal : AggregateRoot<Guid>
{
    private AgentProposal(
        Guid id,
        Guid workspaceId,
        AgentKind kind,
        Guid runId,
        string payloadJson,
        int version,
        ProposalStatus status)
        : base(id)
    {
        WorkspaceId = workspaceId;
        Kind = kind;
        RunId = runId;
        PayloadJson = payloadJson;
        Version = version;
        Status = status;
    }

    private AgentProposal()
        : base(Guid.Empty)
    {
        PayloadJson = string.Empty;
    }

    /// <summary>
    /// Obtém o identificador do workspace.
    /// </summary>
    public Guid WorkspaceId { get; private set; }

    /// <summary>
    /// Obtém o tipo de agente que originou a proposta.
    /// </summary>
    public AgentKind Kind { get; private set; }

    /// <summary>
    /// Obtém a execução que originou esta versão.
    /// </summary>
    public Guid RunId { get; private set; }

    /// <summary>
    /// Obtém o JSON opaco da proposta, sem interpretação de schema.
    /// </summary>
    public string PayloadJson { get; private set; }

    /// <summary>
    /// Obtém o número da versão. A primeira é 1.
    /// </summary>
    public int Version { get; private set; }

    /// <summary>
    /// Obtém o status atual.
    /// </summary>
    public ProposalStatus Status { get; private set; }

    /// <summary>
    /// Obtém a decisão humana, quando já registrada.
    /// </summary>
    public ApprovalDecision? Decision { get; private set; }

    /// <summary>
    /// Cria a versão 1 em <see cref="ProposalStatus.PendingApproval"/>.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace.</param>
    /// <param name="kind">Tipo de agente.</param>
    /// <param name="runId">Execução de origem.</param>
    /// <param name="payloadJson">JSON opaco. String vazia é aceita.</param>
    /// <returns>A proposta criada ou <see cref="Agents.Domain.AgentsErrors.WorkspaceRequired"/>.</returns>
    public static Result<AgentProposal> Create(
        Guid workspaceId,
        AgentKind kind,
        Guid runId,
        string payloadJson)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<AgentProposal>.Failure(AgentsErrors.WorkspaceRequired);
        }

        var proposal = new AgentProposal(
            Guid.NewGuid(),
            workspaceId,
            kind,
            runId,
            payloadJson ?? string.Empty,
            version: 1,
            ProposalStatus.PendingApproval);

        return Result<AgentProposal>.Success(proposal);
    }

    /// <summary>
    /// Marca esta proposta como <see cref="ProposalStatus.Superseded"/> e devolve a próxima versão pendente.
    /// Permitido a partir de <see cref="ProposalStatus.PendingApproval"/> ou <see cref="ProposalStatus.Approved"/>.
    /// </summary>
    /// <param name="payloadJson">JSON opaco da nova versão.</param>
    /// <returns>A sucessora ou <see cref="Agents.Domain.AgentsErrors.ProposalSuperseded"/>.</returns>
    public Result<AgentProposal> Supersede(string payloadJson)
    {
        if (Status is not (ProposalStatus.PendingApproval or ProposalStatus.Approved))
        {
            return Result<AgentProposal>.Failure(AgentsErrors.ProposalSuperseded);
        }

        Status = ProposalStatus.Superseded;

        var successor = new AgentProposal(
            Guid.NewGuid(),
            WorkspaceId,
            Kind,
            RunId,
            payloadJson ?? string.Empty,
            Version + 1,
            ProposalStatus.PendingApproval);

        return Result<AgentProposal>.Success(successor);
    }

    /// <summary>
    /// Aposenta uma proposta aprovada, marcando-a <see cref="ProposalStatus.Superseded"/> sem criar sucessora.
    /// A decisão humana permanece gravada.
    /// </summary>
    /// <returns>Sucesso, ou <see cref="Agents.Domain.AgentsErrors.ProposalSuperseded"/> se o status não for <see cref="ProposalStatus.Approved"/>.</returns>
    public Result MarkSuperseded()
    {
        if (Status != ProposalStatus.Approved)
        {
            return Result.Failure(AgentsErrors.ProposalSuperseded);
        }

        Status = ProposalStatus.Superseded;
        return Result.Success();
    }

    /// <summary>
    /// Escolhe a proposta aprovada vigente: maior <see cref="Version"/> com status <see cref="ProposalStatus.Approved"/>.
    /// Empate de versão desempata pelo identificador descendente.
    /// </summary>
    /// <param name="proposals">Propostas do mesmo workspace e kind. A ordem não importa.</param>
    /// <returns>A vigente ou <see cref="Agents.Domain.AgentsErrors.ProposalNotFound"/>.</returns>
    public static Result<AgentProposal> SelectCurrentApproved(IEnumerable<AgentProposal>? proposals)
    {
        AgentProposal? current = null;
        if (proposals is not null)
        {
            foreach (var proposal in proposals)
            {
                if (proposal is null || proposal.Status != ProposalStatus.Approved)
                {
                    continue;
                }

                if (current is null
                    || proposal.Version > current.Version
                    || (proposal.Version == current.Version && proposal.Id.CompareTo(current.Id) > 0))
                {
                    current = proposal;
                }
            }
        }

        return current is null
            ? Result<AgentProposal>.Failure(AgentsErrors.ProposalNotFound)
            : Result<AgentProposal>.Success(current);
    }

    /// <summary>
    /// Substitui o JSON da proposta ainda pendente. Usado para carimbar a verba na aprovação paga.
    /// </summary>
    /// <param name="payloadJson">JSON já validado pelo gate.</param>
    /// <returns>Sucesso ou <see cref="AgentsErrors.ProposalSuperseded"/>.</returns>
    public Result ReplacePayload(string payloadJson)
    {
        if (Status != ProposalStatus.PendingApproval)
        {
            return Result.Failure(AgentsErrors.ProposalSuperseded);
        }

        PayloadJson = payloadJson ?? string.Empty;
        return Result.Success();
    }

    /// <summary>
    /// Aprova a proposta pendente e grava a decisão. O comentário é opcional e, se vier, é aparado.
    /// </summary>
    /// <param name="decidedByUserId">Usuário que aprovou.</param>
    /// <param name="decidedAtUtc">Instante UTC da aprovação.</param>
    /// <param name="comment">Comentário opcional, até <see cref="ApprovalDecision.CommentMaxLength"/> caracteres.</param>
    /// <returns>A decisão, <see cref="Agents.Domain.AgentsErrors.ProposalSuperseded"/> ou <see cref="Agents.Domain.AgentsErrors.DecisionCommentInvalid"/>.</returns>
    public Result<ApprovalDecision> Approve(Guid decidedByUserId, DateTime decidedAtUtc, string? comment) =>
        Decide(ProposalStatus.Approved, decidedByUserId, decidedAtUtc, comment, commentRequired: false);

    /// <summary>
    /// Recusa a proposta pendente e grava a decisão. O comentário é obrigatório e aparado.
    /// </summary>
    /// <param name="decidedByUserId">Usuário que recusou.</param>
    /// <param name="decidedAtUtc">Instante UTC da recusa.</param>
    /// <param name="comment">Comentário obrigatório, até <see cref="ApprovalDecision.CommentMaxLength"/> caracteres.</param>
    /// <returns>A decisão, <see cref="Agents.Domain.AgentsErrors.ProposalSuperseded"/>, <see cref="Agents.Domain.AgentsErrors.RejectCommentRequired"/> ou <see cref="Agents.Domain.AgentsErrors.DecisionCommentInvalid"/>.</returns>
    public Result<ApprovalDecision> Reject(Guid decidedByUserId, DateTime decidedAtUtc, string? comment) =>
        Decide(ProposalStatus.Rejected, decidedByUserId, decidedAtUtc, comment, commentRequired: true);

    private Result<ApprovalDecision> Decide(
        ProposalStatus next,
        Guid decidedByUserId,
        DateTime decidedAtUtc,
        string? comment,
        bool commentRequired)
    {
        if (Status != ProposalStatus.PendingApproval)
        {
            return Result<ApprovalDecision>.Failure(AgentsErrors.ProposalSuperseded);
        }

        var normalized = NormalizeComment(comment);
        if (normalized.IsFailure)
        {
            return Result<ApprovalDecision>.Failure(normalized.Error);
        }

        if (commentRequired && string.IsNullOrEmpty(normalized.Value))
        {
            return Result<ApprovalDecision>.Failure(AgentsErrors.RejectCommentRequired);
        }

        var decision = ApprovalDecision.Record(Id, decidedByUserId, decidedAtUtc, normalized.Value);
        Decision = decision;
        Status = next;
        return Result<ApprovalDecision>.Success(decision);
    }

    private static Result<string?> NormalizeComment(string? comment)
    {
        if (string.IsNullOrWhiteSpace(comment))
        {
            return Result<string?>.Success(null);
        }

        var trimmed = comment.Trim();
        if (trimmed.Length > ApprovalDecision.CommentMaxLength)
        {
            return Result<string?>.Failure(AgentsErrors.DecisionCommentInvalid);
        }

        return Result<string?>.Success(trimmed);
    }
}
