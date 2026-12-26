using BuildingBlocks.Domain.Abstractions;
using BuildingBlocks.Domain.Primitives;

namespace SiteIntelligence.Domain.Reports;

/// <summary>
/// Relatório de SEO ou GEO de um workspace. Lista vazia de achados é válida quando o site está limpo.
/// </summary>
public sealed class SiteReport : AggregateRoot<Guid>
{
    private readonly List<SiteFinding> _findings;

    private SiteReport(
        Guid id,
        Guid workspaceId,
        SiteReportKind kind,
        Guid? runId,
        SiteReportStatus status,
        int pagesCrawled,
        bool crawlRan,
        IReadOnlyList<SiteFinding> findings,
        DateTime createdAtUtc)
        : base(id)
    {
        WorkspaceId = workspaceId;
        Kind = kind;
        RunId = runId;
        Status = status;
        PagesCrawled = pagesCrawled;
        CrawlRan = crawlRan;
        _findings = [.. findings];
        CreatedAtUtc = createdAtUtc;
    }

    private SiteReport()
        : base(Guid.Empty)
    {
        _findings = [];
        CreatedAtUtc = DateTime.UtcNow;
        Status = SiteReportStatus.Recorded;
    }

    /// <summary>
    /// Obtém o identificador do workspace.
    /// </summary>
    public Guid WorkspaceId { get; private set; }

    /// <summary>
    /// Obtém o tipo do relatório.
    /// </summary>
    public SiteReportKind Kind { get; private set; }

    /// <summary>
    /// Obtém a corrida que originou o relatório. Nulo nos relatórios da fundação sem corrida.
    /// </summary>
    public Guid? RunId { get; private set; }

    /// <summary>
    /// Obtém a situação do relatório em relação à proposta.
    /// </summary>
    public SiteReportStatus Status { get; private set; }

    /// <summary>
    /// Obtém a quantidade de páginas coletadas. Zero só é válido quando o crawl ainda não rodou.
    /// </summary>
    public int PagesCrawled { get; private set; }

    /// <summary>
    /// Indica se a coleta do site já ocorreu para este relatório.
    /// </summary>
    public bool CrawlRan { get; private set; }

    /// <summary>
    /// Obtém o instante UTC de criação do relatório.
    /// </summary>
    public DateTime CreatedAtUtc { get; private set; }

    /// <summary>
    /// Obtém os achados do relatório. A lista vazia representa site limpo.
    /// </summary>
    public IReadOnlyList<SiteFinding> Findings => _findings;

    /// <summary>
    /// Cria um relatório válido ou devolve falha de workspace ou de contrato.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace.</param>
    /// <param name="kind">Tipo do relatório: SEO ou GEO.</param>
    /// <param name="pagesCrawled">Quantidade de páginas coletadas.</param>
    /// <param name="crawlRan">Verdadeiro quando a coleta já ocorreu.</param>
    /// <param name="findings">Achados já validados. Nulo equivale a lista vazia.</param>
    /// <returns>
    /// O relatório criado, <see cref="SiteIntelligenceErrors.WorkspaceRequired"/> ou <see cref="SiteIntelligenceErrors.ReportInvalid"/>.
    /// </returns>
    public static Result<SiteReport> Create(
        Guid workspaceId,
        SiteReportKind kind,
        int pagesCrawled,
        bool crawlRan,
        IReadOnlyList<SiteFinding>? findings) =>
        CreateCore(workspaceId, kind, runId: null, pagesCrawled, crawlRan, findings);

    /// <summary>
    /// Cria um relatório ligado a uma corrida da plataforma.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace.</param>
    /// <param name="kind">Tipo do relatório: SEO ou GEO.</param>
    /// <param name="runId">Identificador da corrida. Vazio falha.</param>
    /// <param name="pagesCrawled">Quantidade de páginas coletadas.</param>
    /// <param name="crawlRan">Verdadeiro quando a coleta já ocorreu.</param>
    /// <param name="findings">Achados já validados. Nulo equivale a lista vazia.</param>
    /// <returns>
    /// O relatório criado, <see cref="SiteIntelligenceErrors.WorkspaceRequired"/> ou <see cref="SiteIntelligenceErrors.ReportInvalid"/>.
    /// </returns>
    public static Result<SiteReport> Create(
        Guid workspaceId,
        SiteReportKind kind,
        Guid runId,
        int pagesCrawled,
        bool crawlRan,
        IReadOnlyList<SiteFinding>? findings)
    {
        if (runId == Guid.Empty)
        {
            return Result<SiteReport>.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        return CreateCore(workspaceId, kind, runId, pagesCrawled, crawlRan, findings);
    }

    /// <summary>
    /// Marca o relatório como ligado à proposta aceita pelo gate.
    /// </summary>
    /// <returns>Sucesso, ou <see cref="SiteIntelligenceErrors.ReportInvalid"/> se o status não for <see cref="SiteReportStatus.Recorded"/>.</returns>
    public Result MarkLinked()
    {
        if (Status != SiteReportStatus.Recorded)
        {
            return Result.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        Status = SiteReportStatus.Linked;
        return Result.Success();
    }

    /// <summary>
    /// Descarta o relatório quando a proposta não foi materializada.
    /// </summary>
    /// <returns>Sucesso, ou <see cref="SiteIntelligenceErrors.ReportInvalid"/> se o status não for <see cref="SiteReportStatus.Recorded"/>.</returns>
    public Result MarkDiscarded()
    {
        if (Status != SiteReportStatus.Recorded)
        {
            return Result.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        Status = SiteReportStatus.Discarded;
        return Result.Success();
    }

    private static Result<SiteReport> CreateCore(
        Guid workspaceId,
        SiteReportKind kind,
        Guid? runId,
        int pagesCrawled,
        bool crawlRan,
        IReadOnlyList<SiteFinding>? findings)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<SiteReport>.Failure(SiteIntelligenceErrors.WorkspaceRequired);
        }

        if (!Enum.IsDefined(kind))
        {
            return Result<SiteReport>.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        if (pagesCrawled < 0)
        {
            return Result<SiteReport>.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        if (crawlRan && pagesCrawled < 1)
        {
            return Result<SiteReport>.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        var items = findings ?? [];
        if (items.Any(finding => finding is null))
        {
            return Result<SiteReport>.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        return Result<SiteReport>.Success(new SiteReport(
            Guid.NewGuid(),
            workspaceId,
            kind,
            runId,
            SiteReportStatus.Recorded,
            pagesCrawled,
            crawlRan,
            items,
            DateTime.UtcNow));
    }
}
