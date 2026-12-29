using BuildingBlocks.Domain.Primitives;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Abstractions;

/// <summary>
/// Porta de aplicação que grava, relê e descarta o relatório produzido por uma corrida.
/// </summary>
public interface ISiteReportStore
{
    /// <summary>
    /// Grava o relatório da corrida ou devolve o identificador já persistido para o mesmo <paramref name="runId"/>.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace.</param>
    /// <param name="kind">Tipo do relatório.</param>
    /// <param name="runId">Identificador da corrida.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O identificador do relatório ou falha de contrato.</returns>
    Task<Result<Guid>> RecordAsync(
        Guid workspaceId,
        SiteReportKind kind,
        Guid runId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Grava o relatório SEO já crawleado ou devolve o persistido para o mesmo <paramref name="runId"/>.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace.</param>
    /// <param name="runId">Identificador da corrida.</param>
    /// <param name="pagesCrawled">Quantidade de páginas HTML coletadas.</param>
    /// <param name="findings">Achados determinísticos, inclusive lista vazia.</param>
    /// <param name="speedStatus">Estado da seção de velocidade.</param>
    /// <param name="speedReason">Motivo quando a velocidade não foi medida.</param>
    /// <param name="lcpMilliseconds">LCP em milissegundos, quando medido.</param>
    /// <param name="inpMilliseconds">INP em milissegundos, quando medido.</param>
    /// <param name="cls">CLS, quando medido.</param>
    /// <param name="summary">Sumário da síntese, ou nulo quando indisponível.</param>
    /// <param name="actions">Ações da síntese ligadas a achados existentes.</param>
    /// <param name="summaryUnavailable">Verdadeiro quando a síntese falhou e o aviso deve ser gravado.</param>
    /// <param name="synthesisLanguageTokens">Tokens de linguagem da síntese.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O relatório gravado ou falha de contrato.</returns>
    Task<Result<SiteReport>> RecordCrawledSeoAsync(
        Guid workspaceId,
        Guid runId,
        int pagesCrawled,
        IReadOnlyList<SiteFinding> findings,
        SiteSpeedStatus speedStatus,
        SiteSpeedNotMeasuredReason speedReason,
        double? lcpMilliseconds,
        double? inpMilliseconds,
        double? cls,
        string? summary = null,
        IReadOnlyList<SiteReportAction>? actions = null,
        bool summaryUnavailable = false,
        int synthesisLanguageTokens = 0,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Grava o relatório GEO já crawleado ou devolve o persistido para o mesmo <paramref name="runId"/>.
    /// A seção de velocidade permanece <c>NotMeasured</c>.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace.</param>
    /// <param name="runId">Identificador da corrida.</param>
    /// <param name="pagesCrawled">Quantidade de páginas HTML coletadas.</param>
    /// <param name="findings">Achados determinísticos, inclusive lista vazia.</param>
    /// <param name="summary">Sumário da síntese, ou nulo quando indisponível.</param>
    /// <param name="actions">Ações da síntese ligadas a achados existentes.</param>
    /// <param name="summaryUnavailable">Verdadeiro quando a síntese falhou e o aviso deve ser gravado.</param>
    /// <param name="synthesisLanguageTokens">Tokens de linguagem da síntese.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O relatório gravado ou falha de contrato.</returns>
    Task<Result<SiteReport>> RecordCrawledGeoAsync(
        Guid workspaceId,
        Guid runId,
        int pagesCrawled,
        IReadOnlyList<SiteFinding> findings,
        string? summary = null,
        IReadOnlyList<SiteReportAction>? actions = null,
        bool summaryUnavailable = false,
        int synthesisLanguageTokens = 0,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém o relatório da corrida.
    /// </summary>
    /// <param name="runId">Identificador da corrida.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O relatório ou <c>null</c> se não existir.</returns>
    Task<SiteReport?> GetByRunIdAsync(Guid runId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Descarta o relatório da corrida quando a proposta não foi materializada.
    /// </summary>
    /// <param name="runId">Identificador da corrida.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Sucesso, <c>Site.ReportNotFound</c> ou falha de transição.</returns>
    Task<Result> DiscardAsync(Guid runId, CancellationToken cancellationToken = default);
}
