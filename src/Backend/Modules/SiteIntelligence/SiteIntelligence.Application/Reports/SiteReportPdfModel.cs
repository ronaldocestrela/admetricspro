using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Reports;

/// <summary>
/// Modelo de leitura usado para montar o HTML do PDF. Não inclui HTML do crawl nem segredo.
/// </summary>
/// <param name="ReportId">Identificador do relatório.</param>
/// <param name="WorkspaceId">Workspace dono do relatório.</param>
/// <param name="Kind">Seo ou Geo.</param>
/// <param name="PagesCrawled">Páginas coletadas.</param>
/// <param name="CreatedAtUtc">Instante UTC de criação.</param>
/// <param name="Summary">Sumário da síntese, ou nulo.</param>
/// <param name="Warnings">Avisos, inclusive Site.SummaryUnavailable.</param>
/// <param name="SpeedStatus">Measured ou NotMeasured.</param>
/// <param name="SpeedReason">Motivo quando a velocidade não foi medida.</param>
/// <param name="LcpMilliseconds">LCP quando medido.</param>
/// <param name="InpMilliseconds">INP quando medido.</param>
/// <param name="Cls">CLS quando medido.</param>
/// <param name="Actions">Ações da síntese.</param>
/// <param name="Findings">Achados determinísticos.</param>
public sealed record SiteReportPdfModel(
    Guid ReportId,
    Guid WorkspaceId,
    string Kind,
    int PagesCrawled,
    DateTime CreatedAtUtc,
    string? Summary,
    IReadOnlyList<string> Warnings,
    string SpeedStatus,
    string SpeedReason,
    double? LcpMilliseconds,
    double? InpMilliseconds,
    double? Cls,
    IReadOnlyList<SiteReportPdfActionModel> Actions,
    IReadOnlyList<SiteReportPdfFindingModel> Findings)
{
    /// <summary>
    /// Projeta o agregado no modelo de PDF.
    /// </summary>
    /// <param name="report">Relatório persistido.</param>
    /// <returns>Modelo sem HTML bruto.</returns>
    public static SiteReportPdfModel From(SiteReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        return new SiteReportPdfModel(
            report.Id,
            report.WorkspaceId,
            report.Kind.ToString(),
            report.PagesCrawled,
            report.CreatedAtUtc,
            report.Summary,
            [.. report.Warnings],
            report.SpeedStatus.ToString(),
            report.SpeedReason.ToString(),
            report.LcpMilliseconds,
            report.InpMilliseconds,
            report.Cls,
            [.. report.Actions.Select(action => new SiteReportPdfActionModel(
                action.FindingCode,
                action.Effort.ToString(),
                action.Impact.ToString()))],
            [.. report.Findings
                .OrderBy(finding => finding.Severity)
                .ThenBy(finding => finding.Code, StringComparer.Ordinal)
                .Select(finding => new SiteReportPdfFindingModel(
                    finding.Code,
                    finding.Severity.ToString(),
                    finding.Url,
                    finding.Evidence,
                    finding.Recommendation))]);
    }
}

/// <summary>
/// Ação da síntese no modelo de PDF.
/// </summary>
/// <param name="FindingCode">Código do achado já existente.</param>
/// <param name="Effort">Esforço estimado.</param>
/// <param name="Impact">Impacto estimado.</param>
public sealed record SiteReportPdfActionModel(string FindingCode, string Effort, string Impact);

/// <summary>
/// Achado no modelo de PDF.
/// </summary>
/// <param name="Code">Código estável.</param>
/// <param name="Severity">Severidade.</param>
/// <param name="Url">URL opcional.</param>
/// <param name="Evidence">Evidência curta.</param>
/// <param name="Recommendation">Recomendação curta.</param>
public sealed record SiteReportPdfFindingModel(
    string Code,
    string Severity,
    string? Url,
    string Evidence,
    string Recommendation);
