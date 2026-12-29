using System.Net;
using System.Text;
using SiteIntelligence.Application.Reports;
using SiteIntelligence.Domain;

namespace SiteIntelligence.Infrastructure.Reports;

/// <summary>
/// Monta o HTML do PDF a partir do template do módulo. Escapa texto do relatório.
/// </summary>
public static class SiteReportHtmlTemplate
{
    /// <summary>
    /// Renderiza o HTML do relatório.
    /// </summary>
    /// <param name="model">Modelo de leitura.</param>
    /// <returns>Documento HTML sem script e sem URL de storage.</returns>
    public static string Render(SiteReportPdfModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        var html = new StringBuilder();
        html.Append("<!DOCTYPE html><html lang=\"pt-BR\"><head><meta charset=\"utf-8\" />");
        html.Append("<title>Relatório ").Append(Encode(model.Kind)).Append("</title>");
        html.Append("<style>");
        html.Append("body{font-family:sans-serif;color:#1f2933;margin:24px;}");
        html.Append("h1,h2{color:#0f172a;} table{border-collapse:collapse;width:100%;margin-top:12px;}");
        html.Append("th,td{border:1px solid #cbd2d9;padding:6px 8px;text-align:left;vertical-align:top;}");
        html.Append(".muted{color:#52606d;}");
        html.Append("</style></head><body>");
        html.Append("<h1>Relatório ").Append(Encode(model.Kind)).Append("</h1>");
        html.Append("<p class=\"muted\">Relatório ").Append(Encode(model.ReportId.ToString("D")));
        html.Append(" · Workspace ").Append(Encode(model.WorkspaceId.ToString("D")));
        html.Append(" · ").Append(Encode(model.CreatedAtUtc.ToString("u")));
        html.Append(" · Páginas coletadas: ").Append(model.PagesCrawled).Append("</p>");

        if (!string.Equals(model.Kind, "Geo", StringComparison.Ordinal))
        {
            html.Append("<h2>Velocidade</h2>");
            if (string.Equals(model.SpeedStatus, "Measured", StringComparison.Ordinal))
            {
                html.Append("<p>LCP: ").Append(model.LcpMilliseconds?.ToString("0") ?? "—");
                html.Append(" ms · INP: ").Append(model.InpMilliseconds?.ToString("0") ?? "—");
                html.Append(" ms · CLS: ").Append(model.Cls?.ToString("0.00") ?? "—").Append("</p>");
            }
            else
            {
                html.Append("<p>NotMeasured");
                if (!string.IsNullOrWhiteSpace(model.SpeedReason))
                {
                    html.Append(" (").Append(Encode(model.SpeedReason)).Append(')');
                }

                html.Append("</p>");
            }
        }

        html.Append("<h2>Sumário</h2>");
        if (model.Warnings.Contains(SiteIntelligenceErrors.SummaryUnavailable.Code, StringComparer.Ordinal)
            || string.IsNullOrWhiteSpace(model.Summary))
        {
            html.Append("<p>Site.SummaryUnavailable</p>");
        }
        else
        {
            html.Append("<p>").Append(Encode(model.Summary)).Append("</p>");
        }

        html.Append("<h2>Ações</h2>");
        if (model.Actions.Count == 0)
        {
            html.Append("<p class=\"muted\">Nenhuma ação da síntese.</p>");
        }
        else
        {
            html.Append("<table><thead><tr><th>Achado</th><th>Esforço</th><th>Impacto</th></tr></thead><tbody>");
            foreach (var action in model.Actions)
            {
                html.Append("<tr><td>").Append(Encode(action.FindingCode)).Append("</td><td>");
                html.Append(Encode(action.Effort)).Append("</td><td>");
                html.Append(Encode(action.Impact)).Append("</td></tr>");
            }

            html.Append("</tbody></table>");
        }

        html.Append("<h2>Achados</h2>");
        if (model.Findings.Count == 0)
        {
            html.Append("<p>Nenhum achado. O site está limpo na amostra coletada.</p>");
        }
        else
        {
            html.Append("<table><thead><tr><th>Severidade</th><th>Código</th><th>URL</th><th>Evidência</th><th>Recomendação</th></tr></thead><tbody>");
            foreach (var finding in model.Findings)
            {
                html.Append("<tr><td>").Append(Encode(finding.Severity)).Append("</td><td>");
                html.Append(Encode(finding.Code)).Append("</td><td>");
                html.Append(Encode(finding.Url)).Append("</td><td>");
                html.Append(Encode(finding.Evidence)).Append("</td><td>");
                html.Append(Encode(finding.Recommendation)).Append("</td></tr>");
            }

            html.Append("</tbody></table>");
        }

        html.Append("</body></html>");
        return html.ToString();
    }

    private static string Encode(string? value) =>
        WebUtility.HtmlEncode(value ?? string.Empty);
}
