namespace Agents.Domain.Paid;

/// <summary>
/// Campanha rascunho do plano.
/// </summary>
/// <param name="Id">Identificador estável do item no plano.</param>
/// <param name="Name">Nome aparado.</param>
/// <param name="Status">Situação do item.</param>
/// <param name="DailyBudget">Orçamento diário positivo.</param>
/// <param name="AdSets">Conjuntos da campanha.</param>
public sealed record PaidCampaignDraft(
    Guid Id,
    string Name,
    PaidPlanItemStatus Status,
    decimal DailyBudget,
    IReadOnlyList<PaidAdSetDraft> AdSets);
