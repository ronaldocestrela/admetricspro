using SiteIntelligence.Contracts.Reports;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Reports;

/// <summary>
/// Projeta o agregado <see cref="SiteReport"/> para o contrato HTTP de leitura.
/// </summary>
public static class SiteReportDtoMapper
{
    /// <summary>
    /// Converte o relatório persistido no DTO de consulta.
    /// </summary>
    /// <param name="report">Agregado com achados, ações e avisos.</param>
    /// <returns>DTO sem HTML, prompt ou segredo.</returns>
    public static SiteReportDto ToDto(SiteReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        return new SiteReportDto(
            report.Id,
            report.WorkspaceId,
            report.Kind.ToString(),
            report.Status.ToString(),
            report.RunId,
            report.PagesCrawled,
            report.CrawlRan,
            report.CreatedAtUtc,
            report.Summary,
            [.. report.Warnings],
            [.. report.Actions.Select(action => new SiteReportActionDto(
                action.FindingCode,
                action.Effort.ToString(),
                action.Impact.ToString()))],
            [.. report.Findings.Select(finding => new SiteFindingDto(
                finding.Id,
                finding.Code,
                finding.Severity.ToString(),
                finding.Url,
                finding.Evidence,
                finding.Recommendation))],
            new SiteReportSpeedDto(
                report.SpeedStatus.ToString(),
                report.SpeedReason.ToString(),
                report.LcpMilliseconds,
                report.InpMilliseconds,
                report.Cls),
            !string.IsNullOrWhiteSpace(report.PdfObjectKey));
    }
}
