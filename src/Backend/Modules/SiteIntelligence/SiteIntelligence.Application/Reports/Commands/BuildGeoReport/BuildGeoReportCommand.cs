using BuildingBlocks.Application.Messaging;

namespace SiteIntelligence.Application.Reports.Commands.BuildGeoReport;

/// <summary>
/// Monta o relatório GEO determinístico a partir do snapshot reutilizado ou de um crawl novo.
/// </summary>
/// <param name="WorkspaceId">Identificador do workspace.</param>
/// <param name="RunId">Identificador da corrida da plataforma.</param>
/// <param name="SeedUrl">URL absoluta https da página inicial, vinda do dossiê montado pelo host.</param>
/// <param name="WorkspaceName">Nome do workspace quando o host o informar; nulo omite a regra de marca.</param>
/// <param name="Offer">Oferta do dossiê montada pelo host. Sem HTML.</param>
/// <param name="MarketCountry">País da praça montado pelo host.</param>
/// <param name="MarketCity">Cidade da praça montada pelo host. Pode ser nula.</param>
public sealed record BuildGeoReportCommand(
    Guid WorkspaceId,
    Guid RunId,
    string SeedUrl,
    string? WorkspaceName,
    string? Offer = null,
    string? MarketCountry = null,
    string? MarketCity = null) : ICommand<BuildGeoReportResult>;
