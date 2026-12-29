using BuildingBlocks.Domain.Primitives;
using SiteIntelligence.Contracts.Reports;

namespace WebApp.Services.SiteIntelligence;

/// <summary>
/// Cliente HTTP dos relatórios de site. Lista, lê e baixa o PDF pela Web API.
/// Não abre banco, não chama storage e não despacha comando in-process.
/// </summary>
public interface ISiteReportsClient
{
    /// <summary>
    /// Lista os relatórios do workspace e kind, do mais recente para o mais antigo.
    /// </summary>
    /// <param name="workspaceId">Workspace dono dos relatórios.</param>
    /// <param name="kind">Nome do kind: <c>Seo</c> ou <c>Geo</c>.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Os relatórios aprováveis ou falha semântica, inclusive <c>Site.WorkspaceRequired</c>.</returns>
    Task<Result<IReadOnlyList<SiteReportDto>>> ListSiteReportsAsync(
        Guid workspaceId,
        string kind,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lê um relatório com achados, sumário, avisos e seção de velocidade.
    /// </summary>
    /// <param name="reportId">Identificador do relatório.</param>
    /// <param name="workspaceId">Workspace esperado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O relatório ou falha semântica, inclusive <c>Site.ReportNotFound</c>.</returns>
    Task<Result<SiteReportDto>> GetSiteReportAsync(
        Guid reportId,
        Guid workspaceId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Compara os achados do relatório atual com o relatório de referência.
    /// </summary>
    /// <param name="reportId">Identificador do relatório atual.</param>
    /// <param name="againstReportId">Identificador do relatório de referência.</param>
    /// <param name="workspaceId">Workspace esperado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O diff ou falha semântica, inclusive <c>Site.ReportNotFound</c> e <c>Site.ReportInvalid</c>.</returns>
    Task<Result<SiteReportDiffDto>> GetSiteReportDiffAsync(
        Guid reportId,
        Guid againstReportId,
        Guid workspaceId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Baixa o PDF autenticado pela Web API. O browser não recebe endpoint do storage.
    /// </summary>
    /// <param name="reportId">Identificador do relatório.</param>
    /// <param name="workspaceId">Workspace esperado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Os bytes do PDF ou falha semântica, inclusive <c>Storage.WriteFailed</c> e <c>Site.PdfRenderFailed</c>.</returns>
    Task<Result<byte[]>> DownloadSiteReportPdfAsync(
        Guid reportId,
        Guid workspaceId,
        CancellationToken cancellationToken = default);
}
