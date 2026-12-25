namespace Agents.Domain.Usage;

/// <summary>
/// Situação de uma reserva de cota ligada a uma corrida.
/// </summary>
public enum AgentUsageReservationStatus
{
    /// <summary>
    /// Unidades reservadas e ainda não liquidadas.
    /// </summary>
    Held = 1,

    /// <summary>
    /// Reserva convertida em consumo efetivo.
    /// </summary>
    Settled = 2,

    /// <summary>
    /// Reserva devolvida porque o provedor não foi chamado.
    /// </summary>
    Released = 3,
}
