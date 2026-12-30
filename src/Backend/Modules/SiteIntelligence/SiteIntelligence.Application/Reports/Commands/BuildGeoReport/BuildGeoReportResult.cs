using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Reports.Commands.BuildGeoReport;

/// <summary>
/// Resultado da montagem do relatório GEO, com o flag de crawl real.
/// </summary>
/// <param name="Report">Relatório persistido.</param>
/// <param name="CrawlPerformed">Verdadeiro quando o coletor rodou nesta chamada. Reuso e replay devolvem falso.</param>
public sealed record BuildGeoReportResult(SiteReport Report, bool CrawlPerformed);
