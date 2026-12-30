namespace SiteIntelligence.Domain.Reports;

/// <summary>
/// Situação do relatório em relação à proposta da corrida.
/// </summary>
public enum SiteReportStatus
{
    /// <summary>
    /// Relatório gravado; a proposta ainda pode ser aceita ou recusada pelo gate.
    /// </summary>
    Recorded = 1,

    /// <summary>
    /// Relatório ligado a uma proposta aceita pelo gate.
    /// </summary>
    Linked = 2,

    /// <summary>
    /// Relatório descartado porque o gate recusou a proposta ou a corrida falhou depois da gravação.
    /// </summary>
    Discarded = 3,
}
