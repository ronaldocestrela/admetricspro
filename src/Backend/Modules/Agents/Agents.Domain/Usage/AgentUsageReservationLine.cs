namespace Agents.Domain.Usage;

/// <summary>
/// Unidade pessimista reservada para uma classe.
/// </summary>
/// <param name="Class">Classe de uso.</param>
/// <param name="Units">Quantidade reservada.</param>
public sealed record AgentUsageReservationLine(AgentUsageClass Class, int Units);
