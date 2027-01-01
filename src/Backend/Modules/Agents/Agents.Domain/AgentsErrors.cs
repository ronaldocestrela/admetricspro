using Agents.Domain.Runs;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Domain;

/// <summary>
/// Catálogo estável de erros do bounded context Agents.
/// </summary>
public static class AgentsErrors
{
    /// <summary>
    /// Erro quando o identificador do workspace é vazio.
    /// </summary>
    public static Error WorkspaceRequired { get; } =
        Error.Validation("Agents.WorkspaceRequired", "O identificador do workspace é obrigatório.");

    /// <summary>
    /// Erro quando o dossiê está fora do contrato ou a revisão já foi substituída.
    /// </summary>
    public static Error DossierInvalid { get; } =
        Error.Validation("Agents.DossierInvalid", "O dossiê está fora do contrato.");

    /// <summary>
    /// Erro quando não há revisão vigente do dossiê.
    /// </summary>
    public static Error DossierNotFound { get; } =
        Error.NotFound("Agents.DossierNotFound", "Não há dossiê vigente para este workspace.");

    /// <summary>
    /// Erro quando o hash de entrada da chave idempotente está vazio, traz o separador ou passa do teto.
    /// </summary>
    public static Error IdempotencyKeyInvalid { get; } =
        Error.Validation("Agents.IdempotencyKeyInvalid", "A chave idempotente da execução está fora do contrato.");

    /// <summary>
    /// Erro quando o POST genérico de corridas recebe um kind disparado só pelo fluxo social.
    /// </summary>
    public static Error KindRequiresSocialTrigger { get; } =
        Error.Validation(
            "Agents.KindRequiresSocialTrigger",
            "A geração de imagem ou vídeo é disparada pelo post orgânico, não por esta rota.");

    /// <summary>
    /// Cria o conflito de uma execução já ativa para a mesma chave, carregando o identificador existente.
    /// </summary>
    /// <param name="runId">Identificador da execução <c>Queued</c> ou <c>Running</c>.</param>
    /// <returns>Erro <c>Agents.RunInProgress</c> com o <paramref name="runId"/>.</returns>
    public static AgentRunInProgressError RunInProgress(Guid runId) => new(runId);

    /// <summary>
    /// Erro quando a execução não existe no banco do tenant.
    /// </summary>
    public static Error RunNotFound { get; } =
        Error.NotFound("Agents.RunNotFound", "A execução do agente não foi localizada.");

    /// <summary>
    /// Erro quando o commit da corrida falha por unicidade e a linha ativa não é relida.
    /// </summary>
    public static Error RunEnqueueFailed { get; } =
        Error.Failure("Agents.RunEnqueueFailed", "Não foi possível gravar a execução do agente.");

    /// <summary>
    /// Erro quando o gate recusa o JSON da proposta ou o kind não tem gate registrado.
    /// </summary>
    public static Error ProposalInvalid { get; } =
        Error.Validation("Agents.ProposalInvalid", "O payload da proposta está fora do contrato.");

    /// <summary>
    /// Erro quando a proposta não existe neste tenant, pertence a outro workspace ou não há aprovada vigente.
    /// </summary>
    public static Error ProposalNotFound { get; } =
        Error.NotFound("Agents.ProposalNotFound", "A proposta do agente não foi localizada.");

    /// <summary>
    /// Erro quando a recusa não traz comentário útil.
    /// </summary>
    public static Error RejectCommentRequired { get; } =
        Error.Validation("Agents.RejectCommentRequired", "A recusa da proposta exige um comentário.");

    /// <summary>
    /// Erro quando o comentário da decisão ultrapassa o teto de 2000 caracteres.
    /// </summary>
    public static Error DecisionCommentInvalid { get; } =
        Error.Validation("Agents.DecisionCommentInvalid", "O comentário da decisão ultrapassa 2000 caracteres.");

    /// <summary>
    /// Erro quando a proposta já foi decidida ou substituída e não aceita nova decisão ou sucessora.
    /// </summary>
    public static Error ProposalSuperseded { get; } =
        Error.Conflict(
            "Agents.ProposalSuperseded",
            "A proposta já foi decidida ou substituída por uma versão mais nova.");

    /// <summary>
    /// Erro quando o handoff é pedido sem proposta aprovada vigente da origem.
    /// </summary>
    public static Error ApprovalRequired { get; } =
        Error.Conflict(
            "Agents.ApprovalRequired",
            "A proposta de origem precisa estar aprovada para abrir o handoff.");

    /// <summary>
    /// Erro quando a cota mensal do plano não comporta a reserva da corrida.
    /// </summary>
    public static Error QuotaExceeded { get; } =
        Error.Conflict("Agents.QuotaExceeded", "A cota do plano para agentes foi excedida neste mês.");

    /// <summary>
    /// Erro quando a flag do estúdio ou a flag do kind está desligada para o tenant.
    /// </summary>
    public static Error AgentDisabled { get; } =
        Error.Forbidden("Agents.AgentDisabled", "O agente está desligado para este tenant.");

    /// <summary>
    /// Erro quando o kill switch de dispatch dos agentes está armado.
    /// </summary>
    public static Error DispatchKilled { get; } =
        Error.Conflict("Agents.DispatchKilled", "O dispatch dos agentes está congelado pelo kill switch.");

    /// <summary>
    /// Erro quando o kill switch de escrita em mídia paga está armado.
    /// </summary>
    public static Error PaidMutationsKilled { get; } =
        Error.Conflict("Agents.PaidMutationsKilled", "A escrita em mídia paga está congelada pelo kill switch.");

    /// <summary>
    /// Erro quando o handoff citado deixou de ser o vigente, ou quando o destino não tem handoff vigente.
    /// </summary>
    public static Error HandoffStale { get; } =
        Error.Conflict(
            "Agents.HandoffStale",
            "O handoff da estratégia não está vigente.");

    /// <summary>
    /// Erro quando a transição de status da execução não é permitida pela máquina de estados.
    /// </summary>
    public static Error InvalidTransition { get; } =
        Error.Conflict("Agents.InvalidTransition", "A transição de status da execução não é permitida.");

    /// <summary>
    /// Erro operacional quando a connection string do tenant não foi informada ao migrador.
    /// </summary>
    public static Error ConnectionStringRequired { get; } =
        Error.Validation("Agents.ConnectionStringRequired", "A connection string do tenant é obrigatória.");

    /// <summary>
    /// Erro operacional quando a migração do schema agents falha ou é cancelada.
    /// </summary>
    public static Error MigrationFailed { get; } =
        Error.Failure("Agents.MigrationFailed", "Falha ao aplicar migrações do schema agents no banco do tenant.");
}
