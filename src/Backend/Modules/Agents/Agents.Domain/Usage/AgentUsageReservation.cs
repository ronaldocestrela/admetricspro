using Agents.Domain;
using BuildingBlocks.Domain.Abstractions;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Domain.Usage;

/// <summary>
/// Reserva de cota de uma corrida, sem prompt nem payload de modelo.
/// </summary>
public sealed class AgentUsageReservation : Entity<Guid>
{
    private AgentUsageReservation(
        Guid id,
        Guid runId,
        AgentUsageClass usageClass,
        int reservedUnits,
        int periodYear,
        int periodMonth)
        : base(id)
    {
        RunId = runId;
        Class = usageClass;
        ReservedUnits = reservedUnits;
        PeriodYear = periodYear;
        PeriodMonth = periodMonth;
        Status = AgentUsageReservationStatus.Held;
    }

    private AgentUsageReservation()
        : base(Guid.Empty)
    {
    }

    /// <summary>
    /// Corrida dona da reserva.
    /// </summary>
    public Guid RunId { get; private set; }

    /// <summary>
    /// Classe reservada.
    /// </summary>
    public AgentUsageClass Class { get; private set; }

    /// <summary>
    /// Unidades reservadas na entrada.
    /// </summary>
    public int ReservedUnits { get; private set; }

    /// <summary>
    /// Unidades efetivamente consumidas após a liquidação.
    /// </summary>
    public int SettledUnits { get; private set; }

    /// <summary>
    /// Situação da reserva.
    /// </summary>
    public AgentUsageReservationStatus Status { get; private set; }

    /// <summary>
    /// Ano civil UTC da reserva.
    /// </summary>
    public int PeriodYear { get; private set; }

    /// <summary>
    /// Mês civil UTC da reserva.
    /// </summary>
    public int PeriodMonth { get; private set; }

    /// <summary>
    /// Abre uma reserva held.
    /// </summary>
    /// <param name="runId">Corrida.</param>
    /// <param name="usageClass">Classe.</param>
    /// <param name="units">Unidades pessimistas.</param>
    /// <param name="year">Ano UTC.</param>
    /// <param name="month">Mês UTC.</param>
    /// <returns>Reserva ou falha de validação.</returns>
    public static Result<AgentUsageReservation> Hold(
        Guid runId,
        AgentUsageClass usageClass,
        int units,
        int year,
        int month)
    {
        if (runId == Guid.Empty || units < 0)
        {
            return Result<AgentUsageReservation>.Failure(AgentsErrors.QuotaExceeded);
        }

        return Result<AgentUsageReservation>.Success(
            new AgentUsageReservation(Guid.NewGuid(), runId, usageClass, units, year, month));
    }

    /// <summary>
    /// Converte a reserva em consumo efetivo.
    /// </summary>
    /// <param name="actualUnits">Uso reportado pelo adaptador.</param>
    /// <returns>Sucesso ou transição inválida.</returns>
    public Result Settle(int actualUnits)
    {
        if (Status != AgentUsageReservationStatus.Held)
        {
            return Result.Failure(AgentsErrors.InvalidTransition);
        }

        SettledUnits = Math.Max(0, actualUnits);
        Status = AgentUsageReservationStatus.Settled;
        return Result.Success();
    }

    /// <summary>
    /// Devolve a reserva sem consumo.
    /// </summary>
    /// <returns>Sucesso ou transição inválida.</returns>
    public Result Release()
    {
        if (Status != AgentUsageReservationStatus.Held)
        {
            return Result.Failure(AgentsErrors.InvalidTransition);
        }

        Status = AgentUsageReservationStatus.Released;
        return Result.Success();
    }
}
