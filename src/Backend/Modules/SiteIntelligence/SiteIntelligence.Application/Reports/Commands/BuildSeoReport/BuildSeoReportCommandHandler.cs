using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Application.Seo;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Reports.Commands.BuildSeoReport;

/// <summary>
/// Orquestra o crawl limitado, as regras SEO, a síntese opcional e a persistência do relatório.
/// </summary>
public sealed class BuildSeoReportCommandHandler : ICommandHandler<BuildSeoReportCommand, SiteReport>
{
    private readonly ISiteCrawler _crawler;
    private readonly ISeoFindingEvaluator _evaluator;
    private readonly ISiteReportStore _store;
    private readonly ISeoReportSummarizer _summarizer;
    private readonly ISiteCrawlSnapshotStore _snapshots;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="BuildSeoReportCommandHandler"/>.
    /// </summary>
    /// <param name="crawler">Coletor limitado do site.</param>
    /// <param name="evaluator">Avaliador das regras SEO e da velocidade opcional.</param>
    /// <param name="store">Store dos relatórios no schema siteintel.</param>
    /// <param name="summarizer">Porta da síntese opcional. Falha não derruba o relatório.</param>
    /// <param name="snapshots">Store do snapshot para reuso GEO. Falha de put não derruba o relatório SEO.</param>
    public BuildSeoReportCommandHandler(
        ISiteCrawler crawler,
        ISeoFindingEvaluator evaluator,
        ISiteReportStore store,
        ISeoReportSummarizer summarizer,
        ISiteCrawlSnapshotStore snapshots)
    {
        _crawler = crawler ?? throw new ArgumentNullException(nameof(crawler));
        _evaluator = evaluator ?? throw new ArgumentNullException(nameof(evaluator));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _summarizer = summarizer ?? throw new ArgumentNullException(nameof(summarizer));
        _snapshots = snapshots ?? throw new ArgumentNullException(nameof(snapshots));
    }

    /// <inheritdoc />
    public async Task<Result<SiteReport>> Handle(BuildSeoReportCommand request, CancellationToken cancellationToken)
    {
        if (request.WorkspaceId == Guid.Empty)
        {
            return Result<SiteReport>.Failure(SiteIntelligenceErrors.WorkspaceRequired);
        }

        if (request.RunId == Guid.Empty)
        {
            return Result<SiteReport>.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        if (!TryCreateSeedUri(request.SeedUrl, out var seedUri))
        {
            return Result<SiteReport>.Failure(SiteIntelligenceErrors.SeedUrlInvalid);
        }

        var existing = await _store.GetByRunIdAsync(request.RunId, cancellationToken);
        if (existing is not null)
        {
            return Result<SiteReport>.Success(existing);
        }

        var crawled = await _crawler.CrawlAsync(seedUri, cancellationToken);
        if (crawled.IsFailure)
        {
            return Result<SiteReport>.Failure(crawled.Error);
        }

        if (crawled.Value.PagesCrawled < 1)
        {
            return Result<SiteReport>.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        await _snapshots.SaveAsync(
            request.WorkspaceId,
            request.RunId,
            SiteReportKind.Seo,
            crawled.Value,
            cancellationToken);

        var evaluated = await _evaluator.EvaluateAsync(
            crawled.Value,
            SeoRuleContext.FromSeed(request.SeedUrl, request.WorkspaceName),
            cancellationToken);
        if (evaluated.IsFailure)
        {
            return Result<SiteReport>.Failure(evaluated.Error);
        }

        var speed = evaluated.Value.Speed;
        var measured = speed.Status == SeoSpeedStatus.Measured && speed.Metrics is not null;
        var synthesis = await SynthesizeAsync(request, evaluated.Value.Findings, cancellationToken);
        return await _store.RecordCrawledSeoAsync(
            request.WorkspaceId,
            request.RunId,
            crawled.Value.PagesCrawled,
            evaluated.Value.Findings,
            measured ? SiteSpeedStatus.Measured : SiteSpeedStatus.NotMeasured,
            measured ? SiteSpeedNotMeasuredReason.None : MapReason(speed.Reason),
            measured ? speed.Metrics!.LcpMilliseconds : null,
            measured ? speed.Metrics!.InpMilliseconds : null,
            measured ? speed.Metrics!.Cls : null,
            synthesis.Summary,
            synthesis.Actions,
            synthesis.Unavailable,
            synthesis.LanguageTokens,
            cancellationToken);
    }

    private async Task<SynthesisOutcome> SynthesizeAsync(
        BuildSeoReportCommand request,
        IReadOnlyList<SiteFinding> findings,
        CancellationToken cancellationToken)
    {
        var summaryRequest = new SeoReportSummaryRequest(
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

    private static SiteSpeedNotMeasuredReason MapReason(SeoSpeedNotMeasuredReason reason) =>
        reason switch
        {
            SeoSpeedNotMeasuredReason.ProviderFailed => SiteSpeedNotMeasuredReason.ProviderFailed,
            SeoSpeedNotMeasuredReason.None => SiteSpeedNotMeasuredReason.None,
            _ => SiteSpeedNotMeasuredReason.MissingApiKey,
        };
}
