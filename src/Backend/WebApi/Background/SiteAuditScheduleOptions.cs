namespace WebApi.Background;

/// <summary>
/// Opções do worker que agenda auditorias SEO e GEO mensais.
/// </summary>
public sealed class SiteAuditScheduleOptions
{
    /// <summary>
    /// Nome da seção em <c>IConfiguration</c> (<c>Agents:SiteAuditSchedule</c>).
    /// </summary>
    public const string SectionName = "Agents:SiteAuditSchedule";

    /// <summary>
    /// Habilita o ciclo de agenda; ligado por padrão para a recorrência mensal.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Intervalo mínimo entre ciclos, em segundos (mínimo 5, padrão 900).
    /// </summary>
    public int IntervalSeconds { get; set; } = 900;
}
