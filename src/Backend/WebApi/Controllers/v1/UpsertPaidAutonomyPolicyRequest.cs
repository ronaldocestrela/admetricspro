namespace WebApi.Controllers.v1;

/// <summary>
/// Corpo do PUT da política de autonomia paga.
/// </summary>
/// <param name="Mode">Nome do enum <c>PaidAutonomyMode</c>.</param>
/// <param name="BudgetFloorPercent">Piso percentual. Ausência usa 50.</param>
public sealed record UpsertPaidAutonomyPolicyRequest(
    string? Mode,
    decimal? BudgetFloorPercent);
