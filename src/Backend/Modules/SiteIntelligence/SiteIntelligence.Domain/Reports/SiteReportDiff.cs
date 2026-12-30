using BuildingBlocks.Domain.Primitives;

namespace SiteIntelligence.Domain.Reports;

/// <summary>
/// Diff de achados entre dois relatórios do mesmo workspace e kind.
/// A identidade do achado é o par código e URL. O identificador GUID não entra na comparação.
/// </summary>
public sealed class SiteReportDiff
{
    private SiteReportDiff(
        Guid reportId,
        Guid againstReportId,
        Guid workspaceId,
        SiteReportKind kind,
        IReadOnlyList<SiteFinding> entered,
        IReadOnlyList<SiteFinding> exited,
        IReadOnlyList<SiteFindingSeverityChange> severityChanged)
    {
        ReportId = reportId;
        AgainstReportId = againstReportId;
        WorkspaceId = workspaceId;
        Kind = kind;
        Entered = entered;
        Exited = exited;
        SeverityChanged = severityChanged;
    }

    /// <summary>
    /// Obtém o relatório atual, o do lado esquerdo da comparação.
    /// </summary>
    public Guid ReportId { get; }

    /// <summary>
    /// Obtém o relatório de referência.
    /// </summary>
    public Guid AgainstReportId { get; }

    /// <summary>
    /// Obtém o workspace dos dois relatórios.
    /// </summary>
    public Guid WorkspaceId { get; }

    /// <summary>
    /// Obtém o kind comum aos dois relatórios.
    /// </summary>
    public SiteReportKind Kind { get; }

    /// <summary>
    /// Obtém os achados que existem só no relatório atual.
    /// </summary>
    public IReadOnlyList<SiteFinding> Entered { get; }

    /// <summary>
    /// Obtém os achados que existem só no relatório de referência.
    /// </summary>
    public IReadOnlyList<SiteFinding> Exited { get; }

    /// <summary>
    /// Obtém os achados cuja severidade mudou. Mudança só de evidência não entra nesta lista.
    /// </summary>
    public IReadOnlyList<SiteFindingSeverityChange> SeverityChanged { get; }

    /// <summary>
    /// Compara o relatório atual com o de referência.
    /// </summary>
    /// <param name="current">Relatório atual.</param>
    /// <param name="against">Relatório de referência.</param>
    /// <returns>
    /// O diff, ou <see cref="SiteIntelligenceErrors.ReportInvalid"/> quando o par é inválido.
    /// </returns>
    public static Result<SiteReportDiff> Compare(SiteReport? current, SiteReport? against)
    {
        if (current is null || against is null)
        {
            return Result<SiteReportDiff>.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        if (current.WorkspaceId != against.WorkspaceId || current.Kind != against.Kind)
        {
            return Result<SiteReportDiff>.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        var entered = new List<SiteFinding>();
        var exited = new List<SiteFinding>();
        var severityChanged = new List<SiteFindingSeverityChange>();
        var againstBuckets = Bucket(against.Findings);
        var currentBuckets = Bucket(current.Findings);
        var keys = currentBuckets.Keys
            .Concat(againstBuckets.Keys)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        foreach (var key in keys)
        {
            currentBuckets.TryGetValue(key, out var currentItems);
            againstBuckets.TryGetValue(key, out var againstItems);
            currentItems ??= [];
            againstItems ??= [];
            var paired = Math.Min(currentItems.Count, againstItems.Count);

            for (var index = 0; index < paired; index++)
            {
                var currentFinding = currentItems[index];
                var againstFinding = againstItems[index];
                if (currentFinding.Severity != againstFinding.Severity)
                {
                    severityChanged.Add(new SiteFindingSeverityChange(currentFinding, againstFinding.Severity));
                }
            }

            for (var index = paired; index < currentItems.Count; index++)
            {
                entered.Add(currentItems[index]);
            }

            for (var index = paired; index < againstItems.Count; index++)
            {
                exited.Add(againstItems[index]);
            }
        }

        return Result<SiteReportDiff>.Success(new SiteReportDiff(
            current.Id,
            against.Id,
            current.WorkspaceId,
            current.Kind,
            entered,
            exited,
            severityChanged));
    }

    private static Dictionary<string, List<SiteFinding>> Bucket(IReadOnlyList<SiteFinding> findings)
    {
        var buckets = new Dictionary<string, List<SiteFinding>>(StringComparer.Ordinal);
        foreach (var finding in findings)
        {
            var key = $"{finding.Code}\n{finding.Url ?? string.Empty}";
            if (!buckets.TryGetValue(key, out var items))
            {
                items = [];
                buckets[key] = items;
            }

            items.Add(finding);
        }

        return buckets;
    }
}
