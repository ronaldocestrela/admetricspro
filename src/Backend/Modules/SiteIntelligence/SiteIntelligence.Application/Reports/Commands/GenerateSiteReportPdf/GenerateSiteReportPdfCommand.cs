using BuildingBlocks.Application.Messaging;

namespace SiteIntelligence.Application.Reports.Commands.GenerateSiteReportPdf;

/// <summary>
/// Gera o PDF do relatório, grava no bucket e persiste <c>PdfObjectKey</c>.
/// </summary>
/// <param name="ReportId">Identificador do relatório.</param>
/// <param name="WorkspaceId">Workspace esperado.</param>
public sealed record GenerateSiteReportPdfCommand(Guid ReportId, Guid WorkspaceId) : ICommand;
