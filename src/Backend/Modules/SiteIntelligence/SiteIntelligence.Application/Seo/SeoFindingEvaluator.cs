using BuildingBlocks.Domain.Primitives;
using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Application.Seo.Rules;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Seo;

/// <summary>
/// Orquestra extração HTML, regras puras e PageSpeed opcional.
/// </summary>
public sealed class SeoFindingEvaluator : ISeoFindingEvaluator
{
    private readonly IHtmlPageExtractor _extractor;
    private readonly IPageSpeedClient _pageSpeed;
    private readonly IndexationSeoRule _indexation = new();
    private readonly MetadataSeoRule _metadata = new();
    private readonly ContentSeoRule _content = new();
    private readonly StructuredDataSeoRule _structuredData = new();
    private readonly SitemapSeoRule _sitemap = new();

    /// <summary>
    /// Inicializa o avaliador com o extrator HTML e o cliente PageSpeed.
    /// </summary>
    /// <param name="extractor">Extrator de HTML.</param>
    /// <param name="pageSpeed">Cliente opcional de velocidade.</param>
    public SeoFindingEvaluator(IHtmlPageExtractor extractor, IPageSpeedClient pageSpeed)
    {
        _extractor = extractor ?? throw new ArgumentNullException(nameof(extractor));
        _pageSpeed = pageSpeed ?? throw new ArgumentNullException(nameof(pageSpeed));
    }

    /// <inheritdoc />
    public async Task<Result<SeoEvaluationResult>> EvaluateAsync(
        SiteCrawlSnapshot snapshot,
        SeoRuleContext context,
        CancellationToken cancellationToken = default)
    {
        if (snapshot is null)
        {
            return Result<SeoEvaluationResult>.Failure(SiteIntelligenceErrors.ReportInvalid);
        }

        context ??= SeoRuleContext.FromSeed(snapshot.SeedUrl);

        var extracted = snapshot.Pages
            .Where(page => page.IsHtml)
            .Select(_extractor.Extract)
            .ToList();
        var input = new SeoRuleInput(snapshot, extracted, context);

        var findings = new List<SiteFinding>();
        findings.AddRange(snapshot.Findings);
        findings.AddRange(_indexation.Evaluate(input));
        findings.AddRange(_metadata.Evaluate(input));
        findings.AddRange(_content.Evaluate(input));
        findings.AddRange(_structuredData.Evaluate(input));
        findings.AddRange(_sitemap.Evaluate(input));

        var speed = await MeasureSpeedAsync(snapshot, findings, cancellationToken);
        return Result<SeoEvaluationResult>.Success(new SeoEvaluationResult(findings, speed));
    }

    private async Task<SeoSpeedSection> MeasureSpeedAsync(
        SiteCrawlSnapshot snapshot,
        List<SiteFinding> findings,
        CancellationToken cancellationToken)
    {
        if (!_pageSpeed.IsConfigured)
        {
            return SeoSpeedSection.NotMeasured(SeoSpeedNotMeasuredReason.MissingApiKey);
        }

        if (!Uri.TryCreate(snapshot.SeedUrl, UriKind.Absolute, out var seed))
        {
            return SeoSpeedSection.NotMeasured(SeoSpeedNotMeasuredReason.ProviderFailed);
        }

        Result<PageSpeedMetrics> measured;
        try
        {
            measured = await _pageSpeed.MeasureAsync(seed, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return SeoSpeedSection.NotMeasured(SeoSpeedNotMeasuredReason.ProviderFailed);
        }

        if (measured.IsFailure)
        {
            return SeoSpeedSection.NotMeasured(SeoSpeedNotMeasuredReason.ProviderFailed);
        }

        EmitSpeedFindings(snapshot.SeedUrl, measured.Value, findings);
        return SeoSpeedSection.Measured(measured.Value);
    }

    private static void EmitSpeedFindings(string url, PageSpeedMetrics metrics, List<SiteFinding> findings)
    {
        if (metrics.LcpMilliseconds > SiteIntelligenceLimits.PoorLcpMilliseconds)
        {
            SeoFindingEmitter.Add(
                findings,
                SeoFindingCodes.LcpPoor,
                SiteFindingSeverity.High,
                url,
                $"LCP medido em {metrics.LcpMilliseconds:0} ms.",
                "Reduzir o LCP para 4 segundos ou menos.");
        }

        if (metrics.InpMilliseconds > SiteIntelligenceLimits.PoorInpMilliseconds)
        {
            SeoFindingEmitter.Add(
                findings,
                SeoFindingCodes.InpPoor,
                SiteFindingSeverity.High,
                url,
                $"INP medido em {metrics.InpMilliseconds:0} ms.",
                "Reduzir o INP para 500 ms ou menos.");
        }

        if (metrics.Cls > SiteIntelligenceLimits.PoorCls)
        {
            SeoFindingEmitter.Add(
                findings,
                SeoFindingCodes.ClsPoor,
                SiteFindingSeverity.High,
                url,
                $"CLS medido em {metrics.Cls:0.00}.",
                "Reduzir o CLS para 0,25 ou menos.");
        }
    }
}
