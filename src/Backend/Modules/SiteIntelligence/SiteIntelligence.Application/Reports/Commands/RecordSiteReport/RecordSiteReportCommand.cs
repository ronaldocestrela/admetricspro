using BuildingBlocks.Application.Messaging;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Reports.Commands.RecordSiteReport;

/// <summary>
/// Grava o relatório de fundação da corrida Seo ou Geo, sem crawl.
/// </summary>
/// <param name="WorkspaceId">Identificador do workspace.</param>
/// <param name="Kind">Tipo do relatório.</param>
/// <param name="RunId">Identificador da corrida da plataforma.</param>
public sealed record RecordSiteReportCommand(
    Guid WorkspaceId,
    SiteReportKind Kind,
    Guid RunId) : ICommand<Guid>;
