using BuildingBlocks.Domain.Abstractions;

namespace Agents.Domain.Usage;

/// <summary>
/// Agregado mensal de uma classe de uso no banco do tenant.
/// </summary>
public sealed class AgentUsageMonth : Entity<Guid>
{
    private AgentUsageMonth(Guid id, int periodYear, int periodMonth, AgentUsageClass usageClass)
        : base(id)
    {
        PeriodYear = periodYear;
        PeriodMonth = periodMonth;
        Class = usageClass;
    }

    private AgentUsageMonth()
        : base(Guid.Empty)
    {
    }

    /// <summary>
    /// Ano civil UTC.
    /// </summary>
    public int PeriodYear { get; private set; }

    /// <summary>
    /// Mês civil UTC.
    /// </summary>
    public int PeriodMonth { get; private set; }

    /// <summary>
    /// Classe contabilizada.
    /// </summary>
    public AgentUsageClass Class { get; private set; }

    /// <summary>
    /// Unidades ainda reservadas.
    /// </summary>
    public int ReservedUnits { get; private set; }

    /// <summary>
    /// Unidades já consumidas.
    /// </summary>
    public int ConsumedUnits { get; private set; }

    /// <summary>
    /// Token de concorrência otimista.
    /// </summary>
    public byte[] RowVersion { get; private set; } = [];

    /// <summary>
    /// Abre a linha do mês para a classe.
    /// </summary>
    /// <param name="year">Ano UTC.</param>
    /// <param name="month">Mês UTC.</param>
    /// <param name="usageClass">Classe de uso.</param>
    /// <returns>Linha zerada do período.</returns>
    public static AgentUsageMonth Open(int year, int month, AgentUsageClass usageClass) =>
        new(Guid.NewGuid(), year, month, usageClass);

    /// <summary>
    /// Soma unidades reservadas.
    /// </summary>
    /// <param name="units">Quantidade a reservar.</param>
    public void AddReserved(int units) => ReservedUnits += units;

    /// <summary>
    /// Soma unidades consumidas.
    /// </summary>
    /// <param name="units">Quantidade consumida.</param>
    public void AddConsumed(int units) => ConsumedUnits += units;

    /// <summary>
    /// Devolve unidades reservadas.
    /// </summary>
    /// <param name="units">Quantidade a liberar.</param>
    public void ReleaseReserved(int units) => ReservedUnits = Math.Max(0, ReservedUnits - units);

    /// <summary>
    /// Uso comprometido: reservado mais consumido.
    /// </summary>
    public int Used => ReservedUnits + ConsumedUnits;
}
