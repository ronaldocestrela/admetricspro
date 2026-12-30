namespace SiteIntelligence.Domain.Reports;

/// <summary>
/// Achado cuja severidade mudou entre o relatório de referência e o atual.
/// </summary>
/// <param name="Finding">Achado no relatório atual.</param>
/// <param name="PreviousSeverity">Severidade no relatório de referência.</param>
public sealed record SiteFindingSeverityChange(
    SiteFinding Finding,
    SiteFindingSeverity PreviousSeverity);
