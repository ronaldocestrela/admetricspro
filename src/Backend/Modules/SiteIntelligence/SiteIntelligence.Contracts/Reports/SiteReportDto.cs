namespace SiteIntelligence.Contracts.Reports;

/// <summary>
/// Relatório de SEO ou GEO consultável pela API. Inclui achados, sumário e avisos.
/// Não inclui HTML, prompt nem segredo.
/// </summary>
/// <param name="Id">Identificador do relatório.</param>
/// <param name="WorkspaceId">Workspace dono do relatório.</param>
/// <param name="Kind">Seo ou Geo.</param>
/// <param name="Status">Recorded, Linked ou Discarded.</param>
/// <param name="RunId">Corrida de origem, quando houver.</param>
/// <param name="PagesCrawled">Quantidade de páginas coletadas.</param>
/// <param name="CrawlRan">Verdadeiro quando a coleta já ocorreu.</param>
/// <param name="CreatedAtUtc">Instante UTC de criação.</param>
/// <param name="Summary">Sumário da síntese, ou nulo quando indisponível.</param>
/// <param name="Warnings">Códigos de aviso, inclusive Site.SummaryUnavailable.</param>
/// <param name="Actions">Ações da síntese. Lista vazia quando a síntese não rodou.</param>
/// <param name="Findings">Achados determinísticos. Lista vazia representa site limpo.</param>
/// <param name="Speed">Seção de velocidade, medida ou NotMeasured.</param>
/// <param name="PdfAvailable">Verdadeiro quando <c>PdfObjectKey</c> está preenchida.</param>
public sealed record SiteReportDto(
    Guid Id,
    Guid WorkspaceId,
    string Kind,
    string Status,
    Guid? RunId,
    int PagesCrawled,
    bool CrawlRan,
    DateTime CreatedAtUtc,
    string? Summary,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<SiteReportActionDto> Actions,
    IReadOnlyList<SiteFindingDto> Findings,
    SiteReportSpeedDto Speed,
    bool PdfAvailable);
