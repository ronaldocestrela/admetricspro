using System.Globalization;
using System.Text.Json;
using BuildingBlocks.Domain.Primitives;
using Microsoft.Extensions.Options;
using SiteIntelligence.Application.Options;
using SiteIntelligence.Application.Seo;
using SiteIntelligence.Domain;

namespace SiteIntelligence.Infrastructure.Seo;

/// <summary>
/// Adaptador HTTP do PageSpeed Insights v5. Sem chave não chama a rede.
/// </summary>
public sealed class HttpPageSpeedClient : IPageSpeedClient
{
    private readonly HttpClient _httpClient;
    private readonly PageSpeedOptions _options;

    /// <summary>
    /// Inicializa o adaptador com o cliente HTTP e as opções PageSpeed.
    /// </summary>
    /// <param name="httpClient">Cliente HTTP tipado.</param>
    /// <param name="options">Chave e URL base. A chave não entra em log.</param>
    public HttpPageSpeedClient(HttpClient httpClient, IOptions<PageSpeedOptions> options)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value ?? new PageSpeedOptions();
    }

    /// <inheritdoc />
    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.ApiKey);

    /// <inheritdoc />
    public async Task<Result<PageSpeedMetrics>> MeasureAsync(
        Uri pageUrl,
        CancellationToken cancellationToken = default)
    {
        if (!IsConfigured)
        {
            return Result<PageSpeedMetrics>.Failure(SiteIntelligenceErrors.PageSpeedUnavailable);
        }

        ArgumentNullException.ThrowIfNull(pageUrl);

        var requestUri = BuildRequestUri(pageUrl);
        try
        {
            using var response = await _httpClient.GetAsync(requestUri, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result<PageSpeedMetrics>.Failure(SiteIntelligenceErrors.PageSpeedUnavailable);
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            if (!TryMap(document.RootElement, out var metrics))
            {
                return Result<PageSpeedMetrics>.Failure(SiteIntelligenceErrors.PageSpeedUnavailable);
            }

            return Result<PageSpeedMetrics>.Success(metrics);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return Result<PageSpeedMetrics>.Failure(SiteIntelligenceErrors.PageSpeedUnavailable);
        }
    }

    private Uri BuildRequestUri(Uri pageUrl)
    {
        var baseUrl = string.IsNullOrWhiteSpace(_options.BaseUrl)
            ? "https://www.googleapis.com/pagespeedonline/v5/runPagespeed"
            : _options.BaseUrl.TrimEnd('/');
        var query =
            $"url={Uri.EscapeDataString(pageUrl.AbsoluteUri)}"
            + $"&key={Uri.EscapeDataString(_options.ApiKey)}"
            + "&strategy=mobile&category=performance";
        return new Uri($"{baseUrl}?{query}");
    }

    private static bool TryMap(JsonElement root, out PageSpeedMetrics metrics)
    {
        metrics = new PageSpeedMetrics(0, 0, 0);
        if (TryReadFieldMetrics(root, out metrics))
        {
            return true;
        }

        return TryReadLighthouse(root, out metrics);
    }

    private static bool TryReadFieldMetrics(JsonElement root, out PageSpeedMetrics metrics)
    {
        metrics = new PageSpeedMetrics(0, 0, 0);
        if (!root.TryGetProperty("loadingExperience", out var experience)
            || !experience.TryGetProperty("metrics", out var field))
        {
            return false;
        }

        if (!TryPercentile(field, "LARGEST_CONTENTFUL_PAINT_MS", out var lcp)
            || !TryPercentile(field, "INTERACTION_TO_NEXT_PAINT", out var inp)
            || !TryPercentile(field, "CUMULATIVE_LAYOUT_SHIFT_SCORE", out var clsRaw))
        {
            return false;
        }

        var cls = clsRaw > 1 ? clsRaw / 100d : clsRaw;
        metrics = new PageSpeedMetrics(lcp, inp, cls);
        return true;
    }

    private static bool TryReadLighthouse(JsonElement root, out PageSpeedMetrics metrics)
    {
        metrics = new PageSpeedMetrics(0, 0, 0);
        if (!root.TryGetProperty("lighthouseResult", out var lighthouse)
            || !lighthouse.TryGetProperty("audits", out var audits))
        {
            return false;
        }

        if (!TryAudit(audits, "largest-contentful-paint", out var lcp)
            || !TryAudit(audits, "cumulative-layout-shift", out var cls))
        {
            return false;
        }

        if (!TryAudit(audits, "interaction-to-next-paint", out var inp)
            && !TryAudit(audits, "experimental-interaction-to-next-paint", out inp))
        {
            inp = 0;
        }

        metrics = new PageSpeedMetrics(lcp, inp, cls);
        return true;
    }

    private static bool TryPercentile(JsonElement metrics, string name, out double value)
    {
        value = 0;
        if (!metrics.TryGetProperty(name, out var metric)
            || !metric.TryGetProperty("percentile", out var percentile))
        {
            return false;
        }

        return TryNumber(percentile, out value);
    }

    private static bool TryAudit(JsonElement audits, string name, out double value)
    {
        value = 0;
        return audits.TryGetProperty(name, out var audit)
            && audit.TryGetProperty("numericValue", out var numeric)
            && TryNumber(numeric, out value);
    }

    private static bool TryNumber(JsonElement element, out double value)
    {
        value = 0;
        if (element.ValueKind == JsonValueKind.Number && element.TryGetDouble(out value))
        {
            return true;
        }

        return element.ValueKind == JsonValueKind.String
            && double.TryParse(element.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
