using BuildingBlocks.Application.Messaging;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Reports.Commands.BuildSeoReport;

/// <summary>
/// Monta o relatório SEO determinístico a partir do crawl e das regras fixas.
/// </summary>
/// <param name="WorkspaceId">Identificador do workspace.</param>
/// <param name="RunId">Identificador da corrida da plataforma.</param>
/// <param name="SeedUrl">URL absoluta https da página inicial, vinda do dossiê montado pelo host.</param>
/// <param name="WorkspaceName">Nome do workspace quando o host o informar; nulo omite a regra de JSON-LD.</param>
public sealed record BuildSeoReportCommand(
    Guid WorkspaceId,
    Guid RunId,
    string SeedUrl,
    string? WorkspaceName) : ICommand<SiteReport>;
