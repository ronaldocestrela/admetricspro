namespace SiteIntelligence.Contracts.Reports;

/// <summary>
/// Diff de achados entre dois relatórios de site. Não inclui HTML, prompt, PDF nem sumário.
/// </summary>
/// <param name="ReportId">Relatório atual.</param>
/// <param name="AgainstReportId">Relatório de referência.</param>
/// <param name="WorkspaceId">Workspace dos dois relatórios.</param>
/// <param name="Kind">Seo ou Geo.</param>
/// <param name="Entered">Achados que existem só no relatório atual.</param>
/// <param name="Exited">Achados que existem só no relatório de referência.</param>
/// <param name="SeverityChanged">Achados cuja severidade mudou.</param>
public sealed record SiteReportDiffDto(
    Guid ReportId,
    Guid AgainstReportId,
    Guid WorkspaceId,
    string Kind,
    IReadOnlyList<SiteFindingDto> Entered,
    IReadOnlyList<SiteFindingDto> Exited,
    IReadOnlyList<SiteReportFindingSeverityChangeDto> SeverityChanged);
