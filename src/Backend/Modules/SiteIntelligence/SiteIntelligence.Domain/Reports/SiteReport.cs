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
        int pagesCrawled,
        bool crawlRan,
        IReadOnlyList<SiteFinding> findings,
        DateTime createdAtUtc)
        : base(id)
    {
        WorkspaceId = workspaceId;
        Kind = kind;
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
            pagesCrawled,
            crawlRan,
            items,
            DateTime.UtcNow));
    }
}
