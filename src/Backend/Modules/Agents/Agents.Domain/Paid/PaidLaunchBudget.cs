namespace Agents.Domain.Paid;

/// <summary>
/// Verba extraída dos itens prontos para subir. Itens só de recomendação ficam de fora.
/// </summary>
/// <param name="Amount">Soma dos orçamentos diários prontos vezes os dias do intervalo.</param>
/// <param name="Currency">Moeda ISO do plano.</param>
/// <param name="Days">Dias do intervalo usado no cálculo.</param>
/// <param name="ReadyItemIds">Identificadores das campanhas <see cref="PaidPlanItemStatus.ReadyToLaunch"/>.</param>
public sealed record PaidLaunchBudget(
    decimal Amount,
    string Currency,
    int Days,
    IReadOnlyList<Guid> ReadyItemIds);
