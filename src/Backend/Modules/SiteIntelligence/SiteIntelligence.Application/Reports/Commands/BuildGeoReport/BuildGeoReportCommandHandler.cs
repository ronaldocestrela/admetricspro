using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Application.Geo;
using SiteIntelligence.Application.Seo;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Reports.Commands.BuildGeoReport;

/// <summary>
/// Orquestra reuso de snapshot, crawl, regras GEO, síntese opcional e persistência do relatório.
/// </summary>
public sealed class BuildGeoReportCommandHandler : ICommandHandler<BuildGeoReportCommand, BuildGeoReportResult>
{
    private readonly ISiteCrawler _crawler;
    private readonly IGeoFindingEvaluator _evaluator;
    private readonly ISiteReportStore _store;
    private readonly IGeoReportSummarizer _summarizer;
    private readonly ISiteCrawlSnapshotStore _snapshots;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="BuildGeoReportCommandHandler"/>.
    /// </summary>
    /// <param name="crawler">Coletor limitado do site.</param>
    /// <param name="evaluator">Avaliador das regras GEO.</param>
    /// <param name="store">Store dos relatórios no schema siteintel.</param>
    /// <param name="summarizer">Porta da síntese opcional. Falha não derruba o relatório.</param>
    /// <param name="snapshots">Store do snapshot para reuso em 24 horas.</param>
    public BuildGeoReportCommandHandler(
        ISiteCrawler crawler,
        IGeoFindingEvaluator evaluator,
        ISiteReportStore store,
        IGeoReportSummarizer summarizer,
        ISiteCrawlSnapshotStore snapshots)
    {
        _crawler = crawler ?? throw new ArgumentNullException(nameof(crawler));
        _evaluator = evaluator ?? throw new ArgumentNullException(nameof(evaluator));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _summarizer = summarizer ?? throw new ArgumentNullException(nameof(summarizer));
        _snapshots = snapshots ?? throw new ArgumentNullException(nameof(snapshots));
    }

    /// <inheritdoc />
    public async Task<Result<BuildGeoReportResult>> Handle(
        BuildGeoReportCommand request,
        CancellationToken cancellationToken)
    {
        if (request.WorkspaceId == Guid.Empty)
        {
            return Result<BuildGeoReportResult>.Failure(SiteIntelligenceErrors.WorkspaceRequired);
        }

        if (request.RunId == Guid.Empty)
        {
            return Result<BuildGeoReportResult>.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        if (!TryCreateSeedUri(request.SeedUrl, out var seedUri))
        {
            return Result<BuildGeoReportResult>.Failure(SiteIntelligenceErrors.SeedUrlInvalid);
        }

        var existing = await _store.GetByRunIdAsync(request.RunId, cancellationToken);
        if (existing is not null)
        {
            return Result<BuildGeoReportResult>.Success(new BuildGeoReportResult(existing, CrawlPerformed: false));
        }

        var crawlPerformed = false;
        SiteCrawlSnapshot snapshot;
        var reusable = await _snapshots.TryGetReusableAsync(request.WorkspaceId, request.SeedUrl, cancellationToken);
        if (reusable.IsSuccess && reusable.Value is not null)
        {
            snapshot = reusable.Value;
        }
        else
        {
            var crawled = await _crawler.CrawlAsync(seedUri, cancellationToken);
            if (crawled.IsFailure)
            {
                return Result<BuildGeoReportResult>.Failure(crawled.Error);
            }

            if (crawled.Value.PagesCrawled < 1)
            {
                return Result<BuildGeoReportResult>.Failure(SiteIntelligenceErrors.ReportInvalid);
            }

            snapshot = crawled.Value;
            crawlPerformed = true;
            await _snapshots.SaveAsync(
                request.WorkspaceId,
                request.RunId,
                SiteReportKind.Geo,
                snapshot,
                cancellationToken);
        }

        if (snapshot.PagesCrawled < 1)
        {
            return Result<BuildGeoReportResult>.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        var evaluated = await _evaluator.EvaluateAsync(
            snapshot,
            GeoRuleContext.FromSeed(request.SeedUrl, request.WorkspaceName, request.Offer),
            cancellationToken);
        if (evaluated.IsFailure)
        {
            return Result<BuildGeoReportResult>.Failure(evaluated.Error);
        }

        var synthesis = await SynthesizeAsync(request, evaluated.Value.Findings, cancellationToken);
        var recorded = await _store.RecordCrawledGeoAsync(
            request.WorkspaceId,
            request.RunId,
            snapshot.PagesCrawled,
            evaluated.Value.Findings,
            synthesis.Summary,
            synthesis.Actions,
            synthesis.Unavailable,
            synthesis.LanguageTokens,
            cancellationToken);
        if (recorded.IsFailure)
        {
            return Result<BuildGeoReportResult>.Failure(recorded.Error);
        }

        return Result<BuildGeoReportResult>.Success(new BuildGeoReportResult(recorded.Value, crawlPerformed));
    }

    private async Task<SynthesisOutcome> SynthesizeAsync(
        BuildGeoReportCommand request,
        IReadOnlyList<SiteFinding> findings,
        CancellationToken cancellationToken)
    {
        var summaryRequest = new GeoReportSummaryRequest(
            findings.Select(finding => new SeoReportFindingSnapshot(
                finding.Code,
                finding.Severity.ToString(),
                finding.Url,
                finding.Evidence,
                finding.Recommendation)).ToList(),
            request.Offer,
            request.MarketCountry,
            request.MarketCity);

        var summarized = await _summarizer.SummarizeAsync(summaryRequest, cancellationToken);
        if (summarized.IsFailure)
        {
            return SynthesisOutcome.Failed(0);
        }

        var sanitized = SeoReportSynthesisSanitizer.Sanitize(
            summarized.Value,
            findings.Select(finding => finding.Code).ToList());
        if (sanitized.IsFailure)
        {
            var tokens = summarized.Value.LanguageTokens < 0 ? 0 : summarized.Value.LanguageTokens;
            return SynthesisOutcome.Failed(tokens);
        }

        return new SynthesisOutcome(
            sanitized.Value.Summary,
            sanitized.Value.Actions,
            Unavailable: false,
            sanitized.Value.LanguageTokens);
    }

    private sealed record SynthesisOutcome(
        string? Summary,
        IReadOnlyList<SiteReportAction>? Actions,
        bool Unavailable,
        int LanguageTokens)
    {
        public static SynthesisOutcome Failed(int languageTokens) =>
            new(null, [], true, languageTokens);
    }

    private static bool TryCreateSeedUri(string? seedUrl, out Uri seedUri)
    {
        seedUri = null!;
        if (string.IsNullOrWhiteSpace(seedUrl)
            || !Uri.TryCreate(seedUrl.Trim(), UriKind.Absolute, out var parsed)
            || !string.Equals(parsed.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        seedUri = parsed;
        return true;
    }
}
