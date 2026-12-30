using BuildingBlocks.Application.Messaging;

namespace SiteIntelligence.Application.Reports.Commands.DiscardSiteReport;

/// <summary>
/// Descarta o relatório da corrida quando o gate recusa a proposta.
/// </summary>
/// <param name="RunId">Identificador da corrida da plataforma.</param>
public sealed record DiscardSiteReportCommand(Guid RunId) : ICommand;
