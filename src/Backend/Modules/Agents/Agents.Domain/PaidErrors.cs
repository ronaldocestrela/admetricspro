using BuildingBlocks.Domain.Primitives;

namespace Agents.Domain;

/// <summary>
/// Catálogo estável de erros do plano de mídia paga e da política de autonomia.
/// </summary>
public static class PaidErrors
{
    /// <summary>
    /// Erro quando o plano cita estratégia vazia ou a aprovação ocorre sem estratégia vigente.
    /// </summary>
    public static Error StrategyRequired { get; } =
        Error.Validation("Paid.StrategyRequired", "O plano de mídia paga exige uma estratégia vigente.");

    /// <summary>
    /// Erro quando um item pronto para subir não tem conta da rede no workspace.
    /// </summary>
    public static Error AccountNotConnected { get; } =
        Error.Validation("Paid.AccountNotConnected", "A conta da rede não está conectada neste workspace.");

    /// <summary>
    /// Erro quando o orçamento do plano ultrapassa o teto do dossiê, do workspace ou da política.
    /// </summary>
    public static Error BudgetAboveCap { get; } =
        Error.Validation("Paid.BudgetAboveCap", "O orçamento do plano ultrapassa o teto vigente.");

    /// <summary>
    /// Erro quando o modo atual não autoriza escrita na rede.
    /// </summary>
    public static Error ActionNotAllowed { get; } =
        Error.Forbidden("Paid.ActionNotAllowed", "O modo de autonomia atual não autoriza esta ação.");

    /// <summary>
    /// Erro quando a escrita na rede é pedida sem verba aprovada.
    /// </summary>
    public static Error PlanNotApproved { get; } =
        Error.Conflict("Paid.PlanNotApproved", "A verba do plano ainda não foi aprovada.");

    /// <summary>
    /// Erro quando a rede ainda não tem adaptador de escrita. A proposta permanece.
    /// </summary>
    public static Error MutationUnavailable { get; } =
        Error.Conflict("Paid.MutationUnavailable", "Esta rede ainda não tem adaptador de escrita.");

    /// <summary>
    /// Erro quando a automação pede aumento de verba, público maior ou campanha nova.
    /// </summary>
    public static Error PolicyDenied { get; } =
        Error.Forbidden("Paid.PolicyDenied", "A política de autonomia recusou esta ação.");

    /// <summary>
    /// Erro quando o JSON do plano, a moeda, o nome, o público, a URL ou o criativo estão fora do contrato.
    /// </summary>
    public static Error PlanInvalid { get; } =
        Error.Validation("Paid.PlanInvalid", "O plano de mídia paga está fora do contrato.");

    /// <summary>
    /// Erro quando o piso de orçamento da política é zero, negativo ou acima de 100%.
    /// </summary>
    public static Error PolicyInvalid { get; } =
        Error.Validation("Paid.PolicyInvalid", "A política de autonomia está fora do contrato.");
}
