namespace Agents.Domain.Paid;

/// <summary>
/// Conjunto rascunho do plano, com público e anúncios.
/// </summary>
/// <param name="Id">Identificador estável do item no plano.</param>
/// <param name="Name">Nome aparado.</param>
/// <param name="AgeMin">Idade mínima.</param>
/// <param name="AgeMax">Idade máxima.</param>
/// <param name="Country">País do público.</param>
/// <param name="City">Cidade do público, ou nulo.</param>
/// <param name="RadiusKm">Raio em quilômetros, ou nulo.</param>
/// <param name="Interests">Interesses, até <see cref="PaidMediaPlanLimits.MaxInterests"/>.</param>
/// <param name="Ads">Anúncios do conjunto.</param>
public sealed record PaidAdSetDraft(
    Guid Id,
    string Name,
    int AgeMin,
    int AgeMax,
    string Country,
    string? City,
    decimal? RadiusKm,
    IReadOnlyList<string> Interests,
    IReadOnlyList<PaidAdDraft> Ads);
