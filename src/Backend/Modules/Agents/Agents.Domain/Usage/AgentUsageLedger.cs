using Agents.Domain;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Domain.Usage;

/// <summary>
/// Ledger em memória de um mês civil UTC. Soma held e consumed por classe e aplica o teto.
/// </summary>
public sealed class AgentUsageLedger
{
    private readonly Dictionary<AgentUsageClass, AgentUsageMonth> _months = [];
    private readonly List<AgentUsageReservation> _reservations = [];

    private AgentUsageLedger(int year, int month)
    {
        Year = year;
        Month = month;
    }

    /// <summary>
    /// Ano civil UTC.
    /// </summary>
    public int Year { get; }

    /// <summary>
    /// Mês civil UTC.
    /// </summary>
    public int Month { get; }

    /// <summary>
    /// Reservas deste ledger.
    /// </summary>
    public IReadOnlyList<AgentUsageReservation> Reservations => _reservations;

    /// <summary>
    /// Abre o ledger do período.
    /// </summary>
    /// <param name="year">Ano UTC.</param>
    /// <param name="month">Mês UTC.</param>
    /// <returns>Ledger vazio do mês.</returns>
    public static AgentUsageLedger Open(int year, int month) => new(year, month);

    /// <summary>
    /// Anexa uma linha de mês já persistida.
    /// </summary>
    /// <param name="month">Linha do período e da classe.</param>
    public void Attach(AgentUsageMonth month)
    {
        ArgumentNullException.ThrowIfNull(month);
        _months[month.Class] = month;
    }

    /// <summary>
    /// Anexa uma reserva já persistida.
    /// </summary>
    /// <param name="reservation">Reserva da corrida.</param>
    public void Attach(AgentUsageReservation reservation)
    {
        ArgumentNullException.ThrowIfNull(reservation);
        _reservations.Add(reservation);
    }

    /// <summary>
    /// Semeia consumo já liquidado, usado pelos testes de teto.
    /// </summary>
    /// <param name="usageClass">Classe.</param>
    /// <param name="units">Unidades já consumidas.</param>
    /// <returns>Sucesso.</returns>
    public Result SeedConsumed(AgentUsageClass usageClass, int units)
    {
        MonthOf(usageClass).AddConsumed(units);
        return Result.Success();
    }

    /// <summary>
    /// Reserva unidades se o teto comportar held + consumed + pedido.
    /// </summary>
    /// <param name="runId">Corrida.</param>
    /// <param name="usageClass">Classe.</param>
    /// <param name="units">Unidades pessimistas.</param>
    /// <param name="ceilings">Tetos do plano.</param>
    /// <returns>Sucesso ou <c>Agents.QuotaExceeded</c>.</returns>
    public Result Reserve(Guid runId, AgentUsageClass usageClass, int units, AgentUsageCeilings ceilings)
    {
        ArgumentNullException.ThrowIfNull(ceilings);
        var month = MonthOf(usageClass);
        if (month.Used + units > ceilings.For(usageClass))
        {
            return Result.Failure(AgentsErrors.QuotaExceeded);
        }

        var held = AgentUsageReservation.Hold(runId, usageClass, units, Year, Month);
        if (held.IsFailure)
        {
            return Result.Failure(held.Error);
        }

        month.AddReserved(units);
        _reservations.Add(held.Value);
        return Result.Success();
    }

    /// <summary>
    /// Liquida a reserva held com o uso reportado.
    /// </summary>
    /// <param name="runId">Corrida.</param>
    /// <param name="usageClass">Classe.</param>
    /// <param name="actualUnits">Uso efetivo.</param>
    /// <returns>Sucesso ou falha de transição.</returns>
    public Result Settle(Guid runId, AgentUsageClass usageClass, int actualUnits)
    {
        var reservation = FindHeld(runId, usageClass);
        if (reservation is null)
        {
            return Result.Success();
        }

        var settled = reservation.Settle(actualUnits);
        if (settled.IsFailure)
        {
            return settled;
        }

        var month = MonthOf(usageClass);
        month.ReleaseReserved(reservation.ReservedUnits);
        month.AddConsumed(reservation.SettledUnits);
        return Result.Success();
    }

    /// <summary>
    /// Libera a reserva held sem consumo.
    /// </summary>
    /// <param name="runId">Corrida.</param>
    /// <param name="usageClass">Classe.</param>
    /// <returns>Sucesso ou falha de transição.</returns>
    public Result Release(Guid runId, AgentUsageClass usageClass)
    {
        var reservation = FindHeld(runId, usageClass);
        if (reservation is null)
        {
            return Result.Success();
        }

        var released = reservation.Release();
        if (released.IsFailure)
        {
            return released;
        }

        MonthOf(usageClass).ReleaseReserved(reservation.ReservedUnits);
        return Result.Success();
    }

    /// <summary>
    /// Unidades comprometidas da classe.
    /// </summary>
    /// <param name="usageClass">Classe.</param>
    /// <returns>Held + consumed.</returns>
    public int Used(AgentUsageClass usageClass) => MonthOf(usageClass).Used;

    /// <summary>
    /// Unidades ainda reservadas da classe.
    /// </summary>
    /// <param name="usageClass">Classe.</param>
    /// <returns>Held.</returns>
    public int Held(AgentUsageClass usageClass) => MonthOf(usageClass).ReservedUnits;

    /// <summary>
    /// Unidades já consumidas da classe.
    /// </summary>
    /// <param name="usageClass">Classe.</param>
    /// <returns>Consumed.</returns>
    public int Consumed(AgentUsageClass usageClass) => MonthOf(usageClass).ConsumedUnits;

    /// <summary>
    /// Linha do mês da classe, anexada ou recém-aberta.
    /// </summary>
    /// <param name="usageClass">Classe.</param>
    /// <returns>Linha mutável do período.</returns>
    public AgentUsageMonth MonthOf(AgentUsageClass usageClass)
    {
        if (_months.TryGetValue(usageClass, out var month))
        {
            return month;
        }

        month = AgentUsageMonth.Open(Year, Month, usageClass);
        _months[usageClass] = month;
        return month;
    }

    private AgentUsageReservation? FindHeld(Guid runId, AgentUsageClass usageClass) =>
        _reservations.FirstOrDefault(item =>
            item.RunId == runId
            && item.Class == usageClass
            && item.Status == AgentUsageReservationStatus.Held);
}
