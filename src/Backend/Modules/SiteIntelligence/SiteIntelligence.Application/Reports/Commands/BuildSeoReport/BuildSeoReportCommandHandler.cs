using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Primitives;
using SiteIntelligence.Application.Abstractions;
using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Application.Seo;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Reports.Commands.BuildSeoReport;

/// <summary>
/// Orquestra o crawl limitado, as regras SEO e a persistência do relatório determinístico.
/// </summary>
public sealed class BuildSeoReportCommandHandler : ICommandHandler<BuildSeoReportCommand, SiteReport>
{
    private readonly ISiteCrawler _crawler;
    private readonly ISeoFindingEvaluator _evaluator;
    private readonly ISiteReportStore _store;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="BuildSeoReportCommandHandler"/>.
    /// </summary>
    /// <param name="crawler">Coletor limitado do site.</param>
    /// <param name="evaluator">Avaliador das regras SEO e da velocidade opcional.</param>
    /// <param name="store">Store dos relatórios no schema siteintel.</param>
    public BuildSeoReportCommandHandler(
        ISiteCrawler crawler,
        ISeoFindingEvaluator evaluator,
        ISiteReportStore store)
    {
        _crawler = crawler ?? throw new ArgumentNullException(nameof(crawler));
        _evaluator = evaluator ?? throw new ArgumentNullException(nameof(evaluator));
        _store = store ?? throw new ArgumentNullException(nameof(store));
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
            cancellationToken);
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
