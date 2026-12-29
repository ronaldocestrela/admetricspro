using Agents.Application.Dossiers.DTOs;
using Agents.Application.Handoffs.DTOs;
using Agents.Application.Proposals.DTOs;
using Agents.Application.Runs.DTOs;
using Agents.Domain.Dossiers;
using Agents.Domain.Runs;
using BuildingBlocks.Domain.Primitives;

namespace WebApp.Services.Agents;

/// <summary>
/// Cliente HTTP do módulo Agents. Lê e grava o dossiê, lista e consulta corridas, lista propostas, consulta handoffs, enfileira e decide.
/// </summary>
public interface IAgentsClient
{
    /// <summary>
    /// Lê a revisão vigente do dossiê.
    /// </summary>
    /// <param name="workspaceId">Workspace dono do briefing.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O dossiê vigente ou falha semântica, inclusive <c>Agents.DossierNotFound</c>.</returns>
    Task<Result<ClientDossierDto>> GetClientDossierAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Grava uma revisão nova do dossiê. Não envia identificador, versão nem status.
    /// </summary>
    /// <param name="workspaceId">Workspace dono do briefing.</param>
    /// <param name="siteUrl">URL absoluta https do site.</param>
    /// <param name="offer">Oferta do cliente.</param>
    /// <param name="icp">ICP do cliente.</param>
    /// <param name="monthlyMediaBudget">Orçamento mensal de mídia. Zero é válido.</param>
    /// <param name="channels">Canais autorizados, na ordem informada. Lista vazia é válida.</param>
    /// <param name="country">País da praça.</param>
    /// <param name="city">Cidade da praça, ou nulo.</param>
    /// <param name="forbiddenTerms">Termos proibidos extras.</param>
    /// <param name="competitors">Concorrentes nomeados no briefing.</param>
    /// <param name="disallowedClaims">Promessas que não podem ser feitas.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>A revisão vigente depois da gravação, ou falha semântica.</returns>
    Task<Result<ClientDossierDto>> UpsertClientDossierAsync(
        Guid workspaceId,
        string? siteUrl,
        string? offer,
        string? icp,
        decimal monthlyMediaBudget,
        IReadOnlyList<AcquisitionChannel> channels,
        string? country,
        string? city,
        IReadOnlyList<string> forbiddenTerms,
        IReadOnlyList<string> competitors,
        IReadOnlyList<string> disallowedClaims,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista as execuções do workspace, da mais recente para a mais antiga.
    /// </summary>
    /// <param name="workspaceId">Workspace dono das corridas.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Os snapshots ou falha semântica.</returns>
    Task<Result<IReadOnlyList<AgentRunDto>>> ListAgentRunsAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lê o snapshot de uma execução. Não devolve prompt nem JSON da proposta.
    /// </summary>
    /// <param name="runId">Identificador da execução.</param>
    /// <param name="workspaceId">Workspace esperado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O snapshot ou falha semântica, inclusive <c>Agents.RunNotFound</c>.</returns>
    Task<Result<AgentRunDto>> GetAgentRunAsync(
        Guid runId,
        Guid workspaceId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista as propostas pendentes de aprovação do workspace.
    /// </summary>
    /// <param name="workspaceId">Workspace dono das propostas.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>As pendentes com o JSON do gate, ou falha semântica.</returns>
    Task<Result<IReadOnlyList<PendingAgentProposalDto>>> ListPendingProposalsAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lê a proposta aprovada vigente do workspace e kind. Sem vigente: <c>Agents.ProposalNotFound</c>.
    /// </summary>
    /// <param name="workspaceId">Workspace dono da proposta.</param>
    /// <param name="agentKind">Kind da vigente, em geral <see cref="AgentKind.Strategist"/>.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>A vigente com o JSON do gate, ou falha semântica.</returns>
    Task<Result<CurrentApprovedProposalDto>> GetCurrentApprovedProposalAsync(
        Guid workspaceId,
        AgentKind agentKind,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista os destinos de handoff elegíveis, bloqueados e stale.
    /// </summary>
    /// <param name="workspaceId">Workspace consultado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>A classificação da UI ou falha semântica.</returns>
    Task<Result<AgentHandoffsDto>> GetHandoffsAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Enfileira uma execução. Não envia teto de cota nem flag.
    /// </summary>
    /// <param name="workspaceId">Workspace da corrida.</param>
    /// <param name="agentKind">Tipo de agente.</param>
    /// <param name="inputHash">Hash opaco da entrada.</param>
    /// <param name="correlationId">Correlação opcional.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O identificador e o status, ou falha semântica inclusive <c>Agents.QuotaExceeded</c>.</returns>
    Task<Result<EnqueueAgentRunDto>> EnqueueAgentRunAsync(
        Guid workspaceId,
        AgentKind agentKind,
        string inputHash,
        Guid? correlationId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Aprova uma proposta pendente. Não publica, não gera mídia e não cria campanha.
    /// </summary>
    /// <param name="proposalId">Identificador da proposta.</param>
    /// <param name="workspaceId">Workspace esperado.</param>
    /// <param name="comment">Comentário opcional.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>A decisão gravada ou falha semântica.</returns>
    Task<Result<AgentProposalDecisionDto>> ApproveProposalAsync(
        Guid proposalId,
        Guid workspaceId,
        string? comment,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Recusa uma proposta pendente. O comentário é obrigatório no servidor.
    /// </summary>
    /// <param name="proposalId">Identificador da proposta.</param>
    /// <param name="workspaceId">Workspace esperado.</param>
    /// <param name="comment">Comentário da recusa.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>A decisão gravada ou falha semântica.</returns>
    Task<Result<AgentProposalDecisionDto>> RejectProposalAsync(
        Guid proposalId,
        Guid workspaceId,
        string? comment,
        CancellationToken cancellationToken = default);
}
