namespace SiteIntelligence.Contracts.Reports;

/// <summary>
/// Achado cuja severidade mudou entre o relatório de referência e o atual.
/// </summary>
/// <param name="Id">Identificador do achado no relatório atual.</param>
/// <param name="Code">Código estável do achado.</param>
/// <param name="Url">URL opcional em que o achado foi observado.</param>
/// <param name="PreviousSeverity">Severidade no relatório de referência.</param>
/// <param name="CurrentSeverity">Severidade no relatório atual.</param>
/// <param name="Evidence">Evidência curta no relatório atual.</param>
/// <param name="Recommendation">Recomendação curta no relatório atual.</param>
public sealed record SiteReportFindingSeverityChangeDto(
    Guid Id,
    string Code,
    string? Url,
    string PreviousSeverity,
    string CurrentSeverity,
    string Evidence,
    string Recommendation);
