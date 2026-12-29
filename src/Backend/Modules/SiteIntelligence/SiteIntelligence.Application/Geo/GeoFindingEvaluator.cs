using BuildingBlocks.Domain.Primitives;
using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Application.Geo.Rules;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Application.Geo;

/// <summary>
/// Orquestra extração HTML e regras puras de GEO.
/// </summary>
public sealed class GeoFindingEvaluator : IGeoFindingEvaluator
{
    private readonly IHtmlPageExtractor _extractor;
    private readonly LlmsTxtGeoRule _llmsTxt = new();
    private readonly AiCrawlerGeoRule _aiCrawler = new();
    private readonly CitabilityGeoRule _citability = new();
    private readonly EntityGeoRule _entity = new();
    private readonly FaqGeoRule _faq = new();

    /// <summary>
    /// Inicializa o avaliador com o extrator HTML.
    /// </summary>
    /// <param name="extractor">Extrator de HTML.</param>
    public GeoFindingEvaluator(IHtmlPageExtractor extractor)
    {
        _extractor = extractor ?? throw new ArgumentNullException(nameof(extractor));
    }

    /// <inheritdoc />
    public Task<Result<GeoEvaluationResult>> EvaluateAsync(
        SiteCrawlSnapshot snapshot,
        GeoRuleContext context,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (snapshot is null)
        {
            return Task.FromResult(Result<GeoEvaluationResult>.Failure(SiteIntelligenceErrors.ReportInvalid));
        }

        context ??= GeoRuleContext.FromSeed(snapshot.SeedUrl);

        var extracted = snapshot.Pages
            .Where(page => page.IsHtml)
            .Select(_extractor.Extract)
            .ToList();
        var input = new GeoRuleInput(snapshot, extracted, context);

        var findings = new List<SiteFinding>();
        findings.AddRange(snapshot.Findings);
        findings.AddRange(_llmsTxt.Evaluate(input));
        findings.AddRange(_aiCrawler.Evaluate(input));
        findings.AddRange(_citability.Evaluate(input));
        findings.AddRange(_entity.Evaluate(input));
        findings.AddRange(_faq.Evaluate(input));

        return Task.FromResult(Result<GeoEvaluationResult>.Success(new GeoEvaluationResult(findings)));
    }
}
