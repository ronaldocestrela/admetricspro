using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SiteIntelligence.Application.Reports.Queries.GetSiteReport;
using SiteIntelligence.Application.Reports.Queries.GetSiteReportDiff;
using SiteIntelligence.Application.Reports.Queries.GetSiteReportPdf;
using SiteIntelligence.Application.Reports.Queries.ListSiteReports;
using SiteIntelligence.Contracts.Reports;
using SiteIntelligence.Domain;

namespace WebApi.Controllers.v1;

/// <summary>
/// Controlador HTTP de leitura dos relatórios de SEO e GEO.
/// </summary>
[Authorize(AuthenticationSchemes = "Tenant")]
[ApiController]
[Route("api/v1/site-reports")]
public sealed class SiteReportsController : ControllerBase
{
    private readonly ICommandBus _sender;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="SiteReportsController"/>.
    /// </summary>
    /// <param name="sender">Mediador in-process ICommandBus.</param>
    public SiteReportsController(ICommandBus sender)
    {
        _sender = sender ?? throw new ArgumentNullException(nameof(sender));
    }

    /// <summary>
    /// Obtém um relatório de site no workspace informado.
    /// </summary>
    /// <param name="id">Identificador do relatório.</param>
    /// <param name="workspaceId">Workspace esperado. Vazio devolve <c>Site.WorkspaceRequired</c>.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Achados, sumário e avisos, ou falha de contrato, autorização ou ausência.</returns>
    [HttpGet("{id:guid}")]
    [EndpointSummary("Obtém um relatório de site no workspace informado")]
    [ProducesResponseType(typeof(Result<SiteReportDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<SiteReportDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<SiteReportDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<SiteReportDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<SiteReportDto>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Result<SiteReportDto>>> GetReport(
        Guid id,
        [FromQuery] Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<SiteReportDto>.Failure(SiteIntelligenceErrors.WorkspaceRequired));
        }

        if (id == Guid.Empty)
        {
            return NotFound(Result<SiteReportDto>.Failure(SiteIntelligenceErrors.ReportNotFound));
        }

        var result = await _sender.SendAsync(new GetSiteReportQuery(id, workspaceId), cancellationToken);
        return Map(result);
    }

    /// <summary>
    /// Compara os achados do relatório com outro relatório do mesmo workspace.
    /// </summary>
    /// <param name="id">Identificador do relatório atual.</param>
    /// <param name="against">Identificador do relatório de referência. Vazio devolve <c>Site.ReportInvalid</c>.</param>
    /// <param name="workspaceId">Workspace esperado. Vazio devolve <c>Site.WorkspaceRequired</c>.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Achados que entraram, saíram ou mudaram de severidade.</returns>
    [HttpGet("{id:guid}/diff")]
    [EndpointSummary("Compara os achados de dois relatórios de site")]
    [ProducesResponseType(typeof(Result<SiteReportDiffDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<SiteReportDiffDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<SiteReportDiffDto>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<SiteReportDiffDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result<SiteReportDiffDto>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Result<SiteReportDiffDto>>> GetDiff(
        Guid id,
        [FromQuery] Guid against,
        [FromQuery] Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<SiteReportDiffDto>.Failure(SiteIntelligenceErrors.WorkspaceRequired));
        }

        if (id == Guid.Empty)
        {
            return NotFound(Result<SiteReportDiffDto>.Failure(SiteIntelligenceErrors.ReportNotFound));
        }

        var result = await _sender.SendAsync(
            new GetSiteReportDiffQuery(id, against, workspaceId),
            cancellationToken);
        return Map(result);
    }

    /// <summary>
    /// Lista os relatórios do workspace e kind, do mais recente para o mais antigo.
    /// </summary>
    /// <param name="workspaceId">Workspace esperado. Vazio devolve <c>Site.WorkspaceRequired</c>.</param>
    /// <param name="kind">Nome do kind: Seo ou Geo. Ausente ou inválido devolve <c>Site.ReportInvalid</c>.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Os relatórios aprováveis, ou falha de contrato ou autorização.</returns>
    [HttpGet]
    [EndpointSummary("Lista os relatórios de site de um workspace e kind")]
    [ProducesResponseType(typeof(Result<IReadOnlyList<SiteReportDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result<IReadOnlyList<SiteReportDto>>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result<IReadOnlyList<SiteReportDto>>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result<IReadOnlyList<SiteReportDto>>), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<Result<IReadOnlyList<SiteReportDto>>>> ListReports(
        [FromQuery] Guid workspaceId,
        [FromQuery] string? kind,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result<IReadOnlyList<SiteReportDto>>.Failure(SiteIntelligenceErrors.WorkspaceRequired));
        }

        var result = await _sender.SendAsync(new ListSiteReportsQuery(workspaceId, kind ?? string.Empty), cancellationToken);
        return Map(result);
    }

    /// <summary>
    /// Baixa o PDF do relatório pela Web API. O browser não recebe endpoint do storage.
    /// </summary>
    /// <param name="id">Identificador do relatório.</param>
    /// <param name="workspaceId">Workspace esperado. Vazio devolve <c>Site.WorkspaceRequired</c>.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Arquivo PDF ou falha de contrato, autorização, ausência ou storage.</returns>
    [HttpGet("{id:guid}/pdf")]
    [EndpointSummary("Baixa o PDF do relatório de site pela Web API")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(Result), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadPdf(
        Guid id,
        [FromQuery] Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
        {
            return BadRequest(Result.Failure(SiteIntelligenceErrors.WorkspaceRequired));
        }

        if (id == Guid.Empty)
        {
            return NotFound(Result.Failure(SiteIntelligenceErrors.ReportNotFound));
        }

        var result = await _sender.SendAsync(new GetSiteReportPdfQuery(id, workspaceId), cancellationToken);
        if (result.IsFailure)
        {
            return result.Error.Type switch
            {
                ErrorType.Unauthorized => Unauthorized(result),
                ErrorType.Forbidden => StatusCode(StatusCodes.Status403Forbidden, result),
                ErrorType.NotFound => NotFound(result),
                _ => BadRequest(result)
            };
        }

        return File(result.Value, "application/pdf", $"site-report-{id:N}.pdf");
    }

    private ActionResult<Result<T>> Map<T>(Result<T> result)
    {
        if (result.IsSuccess)
        {
            return Ok(result);
        }

        return result.Error.Type switch
        {
            ErrorType.Unauthorized => Unauthorized(result),
            ErrorType.Forbidden => StatusCode(StatusCodes.Status403Forbidden, result),
            ErrorType.NotFound => NotFound(result),
            ErrorType.Conflict => Conflict(result),
            _ => BadRequest(result)
        };
    }
}
