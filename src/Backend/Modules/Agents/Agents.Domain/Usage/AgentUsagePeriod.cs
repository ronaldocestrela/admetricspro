namespace Agents.Domain.Usage;

/// <summary>
/// Mês civil UTC usado para agregar o ledger.
/// </summary>
/// <param name="Year">Ano UTC.</param>
/// <param name="Month">Mês UTC, de 1 a 12.</param>
public readonly record struct AgentUsagePeriod(int Year, int Month)
{
    /// <summary>
    /// Obtém o período civil UTC do instante informado.
    /// </summary>
    /// <param name="utc">Instante em UTC.</param>
    /// <returns>Ano e mês civis UTC.</returns>
    public static AgentUsagePeriod FromUtc(DateTime utc) => new(utc.Year, utc.Month);
}
