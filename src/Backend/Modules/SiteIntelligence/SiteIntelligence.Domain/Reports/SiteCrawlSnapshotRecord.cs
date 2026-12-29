using BuildingBlocks.Domain.Abstractions;
using BuildingBlocks.Domain.Primitives;

namespace SiteIntelligence.Domain.Reports;

/// <summary>
/// Metadados do snapshot de crawl. O JSON das páginas fica no object storage.
/// </summary>
public sealed class SiteCrawlSnapshotRecord : Entity<Guid>
{
    private SiteCrawlSnapshotRecord(
        Guid id,
        Guid workspaceId,
        string seedUrl,
        DateTime capturedAtUtc,
        int pagesCrawled,
        string objectKey,
        SiteReportKind sourceKind,
        Guid sourceRunId)
        : base(id)
    {
        WorkspaceId = workspaceId;
        SeedUrl = seedUrl;
        CapturedAtUtc = capturedAtUtc;
        PagesCrawled = pagesCrawled;
        ObjectKey = objectKey;
        SourceKind = sourceKind;
        SourceRunId = sourceRunId;
    }

    private SiteCrawlSnapshotRecord()
        : base(Guid.Empty)
    {
        SeedUrl = string.Empty;
        ObjectKey = string.Empty;
        CapturedAtUtc = DateTime.UtcNow;
    }

    /// <summary>
    /// Obtém o workspace dono do snapshot.
    /// </summary>
    public Guid WorkspaceId { get; private set; }

    /// <summary>
    /// Obtém a URL semente usada na coleta.
    /// </summary>
    public string SeedUrl { get; private set; }

    /// <summary>
    /// Obtém o instante UTC em que o snapshot foi capturado.
    /// </summary>
    public DateTime CapturedAtUtc { get; private set; }

    /// <summary>
    /// Obtém a quantidade de páginas HTML coletadas.
    /// </summary>
    public int PagesCrawled { get; private set; }

    /// <summary>
    /// Obtém a chave do JSON no bucket de relatórios.
    /// </summary>
    public string ObjectKey { get; private set; }

    /// <summary>
    /// Obtém o kind da corrida que originou o crawl.
    /// </summary>
    public SiteReportKind SourceKind { get; private set; }

    /// <summary>
    /// Obtém a corrida que originou o crawl.
    /// </summary>
    public Guid SourceRunId { get; private set; }

    /// <summary>
    /// Cria os metadados válidos ou devolve falha de contrato.
    /// </summary>
    /// <param name="workspaceId">Identificador do workspace.</param>
    /// <param name="seedUrl">URL semente absoluta.</param>
    /// <param name="capturedAtUtc">Instante UTC da captura.</param>
    /// <param name="pagesCrawled">Páginas HTML coletadas. Precisa ser pelo menos 1.</param>
    /// <param name="objectKey">Chave do JSON no bucket de relatórios.</param>
    /// <param name="sourceKind">Kind da corrida de origem.</param>
    /// <param name="sourceRunId">Corrida de origem.</param>
    /// <param name="id">Identificador explícito alinhado à chave do objeto. Nulo gera um novo.</param>
    /// <returns>O registro criado, <see cref="SiteIntelligenceErrors.WorkspaceRequired"/> ou <see cref="SiteIntelligenceErrors.ReportInvalid"/>.</returns>
    public static Result<SiteCrawlSnapshotRecord> Create(
        Guid workspaceId,
        string? seedUrl,
        DateTime capturedAtUtc,
        int pagesCrawled,
        string? objectKey,
        SiteReportKind sourceKind,
        Guid sourceRunId,
        Guid? id = null)
    {
        if (workspaceId == Guid.Empty)
        {
            return Result<SiteCrawlSnapshotRecord>.Failure(SiteIntelligenceErrors.WorkspaceRequired);
        }

        var normalizedSeed = seedUrl?.Trim() ?? string.Empty;
        var normalizedKey = objectKey?.Trim() ?? string.Empty;
        if (normalizedSeed.Length == 0
            || normalizedSeed.Length > SiteIntelligenceLimits.MaxUrlLength
            || pagesCrawled < 1
            || normalizedKey.Length == 0
            || normalizedKey.Length > SiteIntelligenceLimits.MaxPdfObjectKeyLength
            || !Enum.IsDefined(sourceKind)
            || sourceRunId == Guid.Empty)
        {
            return Result<SiteCrawlSnapshotRecord>.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        var captured = capturedAtUtc.Kind == DateTimeKind.Utc
            ? capturedAtUtc
            : DateTime.SpecifyKind(capturedAtUtc, DateTimeKind.Utc);

        var recordId = id is { } explicitId && explicitId != Guid.Empty ? explicitId : Guid.NewGuid();
        return Result<SiteCrawlSnapshotRecord>.Success(new SiteCrawlSnapshotRecord(
            recordId,
            workspaceId,
            normalizedSeed,
            captured,
            pagesCrawled,
            normalizedKey,
            sourceKind,
            sourceRunId));
    }
}
