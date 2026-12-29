using System.Text.Json;
using System.Text.Json.Serialization;
using BuildingBlocks.Domain.Primitives;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Crawl;

/// <summary>
/// Serializa o snapshot de crawl em JSON para o object storage. Sem segredo e sem prompt.
/// </summary>
public static class SiteCrawlSnapshotSerializer
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>
    /// Converte o snapshot em JSON UTF-8.
    /// </summary>
    /// <param name="snapshot">Snapshot em memória.</param>
    /// <returns>Bytes JSON.</returns>
    public static byte[] Serialize(SiteCrawlSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var payload = new SnapshotPayload(
            snapshot.SeedUrl,
            snapshot.Pages.Select(page => new PagePayload(
                page.Url,
                page.StatusCode,
                page.ContentType,
                page.Body,
                page.IsHtml,
                page.XRobotsTag)).ToList(),
            snapshot.RobotsTxt,
            snapshot.SitemapXml,
            snapshot.Findings.Select(finding => new FindingPayload(
                finding.Code,
                finding.Severity.ToString(),
                finding.Url,
                finding.Evidence,
                finding.Recommendation)).ToList(),
            snapshot.PagesCrawled,
            snapshot.LimitReached,
            snapshot.LlmsTxt);
        return JsonSerializer.SerializeToUtf8Bytes(payload, JsonOptions);
    }

    /// <summary>
    /// Reconstrói o snapshot a partir do JSON persistido.
    /// </summary>
    /// <param name="utf8Json">Bytes JSON.</param>
    /// <returns>O snapshot ou <see cref="SiteIntelligenceErrors.ReportInvalid"/>.</returns>
    public static Result<SiteCrawlSnapshot> Deserialize(ReadOnlySpan<byte> utf8Json)
    {
        try
        {
            var payload = JsonSerializer.Deserialize<SnapshotPayload>(utf8Json, JsonOptions);
            if (payload is null || string.IsNullOrWhiteSpace(payload.SeedUrl) || payload.Pages is null)
            {
                return Result<SiteCrawlSnapshot>.Failure(SiteIntelligenceErrors.ReportInvalid);
            }

            var findings = new List<SiteFinding>();
            foreach (var item in payload.Findings ?? [])
            {
                if (!Enum.TryParse<SiteFindingSeverity>(item.Severity, ignoreCase: true, out var severity))
                {
                    return Result<SiteCrawlSnapshot>.Failure(SiteIntelligenceErrors.ReportInvalid);
                }

                var created = SiteFinding.Create(
                    item.Code ?? string.Empty,
                    severity,
                    item.Url,
                    item.Evidence ?? string.Empty,
                    item.Recommendation ?? string.Empty);
                if (created.IsFailure)
                {
                    return Result<SiteCrawlSnapshot>.Failure(created.Error);
                }

                findings.Add(created.Value);
            }

            var pages = payload.Pages
                .Select(page => new SiteCrawledPage(
                    page.Url ?? string.Empty,
                    page.StatusCode,
                    page.ContentType,
                    page.Body,
                    page.IsHtml,
                    page.XRobotsTag))
                .ToList();

            return Result<SiteCrawlSnapshot>.Success(new SiteCrawlSnapshot(
                payload.SeedUrl,
                pages,
                payload.RobotsTxt,
                payload.SitemapXml,
                findings,
                payload.PagesCrawled,
                payload.LimitReached,
                payload.LlmsTxt));
        }
        catch (JsonException)
        {
            return Result<SiteCrawlSnapshot>.Failure(SiteIntelligenceErrors.ReportInvalid);
        }
    }

    /// <summary>
    /// JSON persistido do snapshot.
    /// </summary>
    private sealed record SnapshotPayload(
        string? SeedUrl,
        List<PagePayload>? Pages,
        string? RobotsTxt,
        string? SitemapXml,
        List<FindingPayload>? Findings,
        int PagesCrawled,
        bool LimitReached,
        string? LlmsTxt);

    /// <summary>
    /// Página no JSON do snapshot.
    /// </summary>
    private sealed record PagePayload(
        string? Url,
        int StatusCode,
        string? ContentType,
        string? Body,
        bool IsHtml,
        string? XRobotsTag);

    /// <summary>
    /// Achado de coleta no JSON do snapshot.
    /// </summary>
    private sealed record FindingPayload(
        string? Code,
        string? Severity,
        string? Url,
        string? Evidence,
        string? Recommendation);
}
