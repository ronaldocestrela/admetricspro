using System.Net;
using System.Net.Sockets;
using BuildingBlocks.Domain.Primitives;
using Microsoft.Extensions.Options;
using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Application.Options;
using SiteIntelligence.Domain;
using SiteIntelligence.Domain.Reports;

namespace SiteIntelligence.Infrastructure.Crawl;

/// <summary>
/// Coletor HTTP limitado. Segue só o mesmo host, respeita robots.txt e não lança para falha de coleta.
/// </summary>
public sealed class HttpSiteCrawler : ISiteCrawler
{
    private readonly HttpClient _httpClient;
    private readonly SiteCrawlOptions _options;

    /// <summary>
    /// Inicializa o coletor com o cliente HTTP e as opções de teto.
    /// </summary>
    /// <param name="httpClient">Cliente HTTP. Redirect automático deve estar desligado no handler de produção.</param>
    /// <param name="options">Tetos, user-agent e política de host.</param>
    public HttpSiteCrawler(HttpClient httpClient, IOptions<SiteCrawlOptions> options)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value ?? new SiteCrawlOptions();
    }

    /// <inheritdoc />
    public async Task<Result<SiteCrawlSnapshot>> CrawlAsync(Uri seedUrl, CancellationToken cancellationToken = default)
    {
        var seedCheck = ValidateSeed(seedUrl);
        if (seedCheck.IsFailure)
        {
            return Result<SiteCrawlSnapshot>.Failure(seedCheck.Error);
        }

        var hostCheck = await EnsureHostAllowedAsync(seedUrl, cancellationToken);
        if (hostCheck.IsFailure)
        {
            return Result<SiteCrawlSnapshot>.Failure(hostCheck.Error);
        }

        using var gate = new SemaphoreSlim(Math.Max(1, _options.MaxConcurrentRequests));
        var findings = new List<SiteFinding>();
        var pages = new List<SiteCrawledPage>();

        var robotsUri = new Uri(seedUrl, "/robots.txt");
        var sitemapUri = new Uri(seedUrl, "/sitemap.xml");
        var llmsUri = new Uri(seedUrl, "/llms.txt");

        var robotsFetch = await FetchAsync(robotsUri, seedUrl.Host, gate, cancellationToken, expectHome: false);
        var robotsTxt = robotsFetch.Succeeded && robotsFetch.StatusCode is >= 200 and < 300
            ? robotsFetch.Body
            : null;

        var llmsTxt = await FetchLlmsTxtAsync(llmsUri, seedUrl.Host, robotsTxt, gate, cancellationToken);

        var homeFetch = await FetchFollowingRedirectsAsync(seedUrl, seedUrl.Host, gate, cancellationToken, expectHome: true);
        if (!homeFetch.Succeeded)
        {
            return Result<SiteCrawlSnapshot>.Failure(SiteIntelligenceErrors.UrlUnreachable);
        }

        TryAddHtmlPage(homeFetch, pages, findings, robotsTxt);

        var sitemapFetch = await FetchAsync(sitemapUri, seedUrl.Host, gate, cancellationToken, expectHome: false);
        var sitemapXml = sitemapFetch.Succeeded && sitemapFetch.StatusCode is >= 200 and < 300
            ? sitemapFetch.Body
            : null;

        var sitemapUrls = SitemapXmlParser.ParseSameHost(sitemapXml, seedUrl.Host, _options.MaxSitemapUrls);
        var limitReached = false;
        var pending = new List<Uri>();
        foreach (var candidate in sitemapUrls)
        {
            if (IsSameDocument(candidate, homeFetch.FinalUri ?? seedUrl))
            {
                continue;
            }

            pending.Add(candidate);
        }

        if (pages.Count + pending.Count > _options.MaxHtmlPages)
        {
            limitReached = true;
        }

        var remainingSlots = Math.Max(0, _options.MaxHtmlPages - pages.Count);
        if (pending.Count > remainingSlots)
        {
            pending = pending.Take(remainingSlots).ToList();
            limitReached = true;
        }

        var sitemapIndex = 0;
        while (sitemapIndex < pending.Count && pages.Count < _options.MaxHtmlPages)
        {
            var batch = pending.Skip(sitemapIndex).Take(_options.MaxConcurrentRequests).ToList();
            sitemapIndex += batch.Count;

            var tasks = batch.Select(async uri =>
            {
                var path = uri.AbsolutePath;
                if (!RobotsTxtParser.IsAllowed(robotsTxt, _options.UserAgent, path))
                {
                    return (Uri: uri, Fetch: (FetchOutcome?)null, Disallowed: true);
                }

                var hostOk = await EnsureHostAllowedAsync(uri, cancellationToken);
                if (hostOk.IsFailure)
                {
                    return (Uri: uri, Fetch: (FetchOutcome?)null, Disallowed: false);
                }

                var fetch = await FetchFollowingRedirectsAsync(uri, seedUrl.Host, gate, cancellationToken, expectHome: false);
                return (Uri: uri, Fetch: (FetchOutcome?)fetch, Disallowed: false);
            });

            var outcomes = await Task.WhenAll(tasks);
            foreach (var outcome in outcomes)
            {
                if (outcome.Disallowed)
                {
                    AddFinding(
                        findings,
                        SiteIntelligenceErrors.RobotsDisallow.Code,
                        SiteFindingSeverity.Medium,
                        outcome.Uri.ToString(),
                        "robots.txt proíbe o coletor nesta URL.",
                        "Revisar o Disallow ou liberar o user-agent AdMetricsProSiteAudit se a URL deve ser auditada.");
                    continue;
                }

                if (outcome.Fetch is null || !outcome.Fetch.Succeeded)
                {
                    AddFinding(
                        findings,
                        SiteIntelligenceErrors.HttpError.Code,
                        SiteFindingSeverity.High,
                        outcome.Uri.ToString(),
                        "A URL do sitemap não respondeu dentro do teto.",
                        "Verificar disponibilidade e tempo de resposta desta URL.");
                    continue;
                }

                TryAddHtmlPage(outcome.Fetch, pages, findings, robotsTxt);
            }
        }

        if (limitReached)
        {
            AddFinding(
                findings,
                SiteIntelligenceErrors.CrawlLimitExceeded.Code,
                SiteFindingSeverity.Info,
                seedUrl.ToString(),
                "O coletor parou no teto de páginas HTML.",
                "A amostra limitada segue válida; o restante do sitemap não foi baixado.");
        }

        var snapshot = new SiteCrawlSnapshot(
            seedUrl.ToString(),
            pages,
            robotsTxt,
            sitemapXml,
            findings,
            pages.Count,
            limitReached,
            llmsTxt);

        return Result<SiteCrawlSnapshot>.Success(snapshot);
    }

    private Result ValidateSeed(Uri? seedUrl)
    {
        if (seedUrl is null || !seedUrl.IsAbsoluteUri || string.IsNullOrEmpty(seedUrl.Host))
        {
            return Result.Failure(SiteIntelligenceErrors.SeedUrlInvalid);
        }

        if (string.Equals(seedUrl.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return Result.Success();
        }

        if (_options.AllowLoopback
            && string.Equals(seedUrl.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            && IsLoopbackHost(seedUrl.Host))
        {
            return Result.Success();
        }

        return Result.Failure(SiteIntelligenceErrors.SeedUrlInvalid);
    }

    private async Task<Result> EnsureHostAllowedAsync(Uri uri, CancellationToken cancellationToken)
    {
        if (!_options.EnforcePublicHosts)
        {
            return Result.Success();
        }

        if (_options.AllowLoopback && IsLoopbackHost(uri.Host))
        {
            return Result.Success();
        }

        IPAddress[] addresses;
        try
        {
            addresses = await Dns.GetHostAddressesAsync(uri.Host, cancellationToken);
        }
        catch (Exception)
        {
            return Result.Failure(SiteIntelligenceErrors.UrlUnreachable);
        }

        if (addresses.Length == 0)
        {
            return Result.Failure(SiteIntelligenceErrors.UrlUnreachable);
        }

        foreach (var address in addresses)
        {
            if (IsBlockedAddress(address))
            {
                return Result.Failure(SiteIntelligenceErrors.SeedUrlInvalid);
            }
        }

        return Result.Success();
    }

    private bool IsBlockedAddress(IPAddress address)
    {
        if (IPAddress.IsLoopback(address))
        {
            return !_options.AllowLoopback;
        }

        if (address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6UniqueLocal)
        {
            return true;
        }

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var bytes = address.GetAddressBytes();
            if (bytes[0] == 10
                || bytes[0] == 127
                || (bytes[0] == 192 && bytes[1] == 168)
                || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
                || (bytes[0] == 169 && bytes[1] == 254)
                || bytes[0] == 0)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsLoopbackHost(string host) =>
        string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
        || (IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address));

    private async Task<FetchOutcome> FetchFollowingRedirectsAsync(
        Uri start,
        string expectedHost,
        SemaphoreSlim gate,
        CancellationToken cancellationToken,
        bool expectHome)
    {
        var current = start;
        for (var hop = 0; hop <= _options.MaxRedirects; hop++)
        {
            if (!string.Equals(current.Host, expectedHost, StringComparison.OrdinalIgnoreCase))
            {
                return FetchOutcome.Failed();
            }

            if (!IsAllowedScheme(current, hop == 0 && expectHome))
            {
                return FetchOutcome.Failed();
            }

            var fetch = await FetchAsync(current, expectedHost, gate, cancellationToken, expectHome);
            if (!fetch.Succeeded)
            {
                return fetch;
            }

            if (fetch.StatusCode is < 300 or >= 400 || fetch.RedirectLocation is null)
            {
                return fetch;
            }

            var next = fetch.RedirectLocation;
            if (!next.IsAbsoluteUri)
            {
                next = new Uri(current, next);
            }

            if (!string.Equals(next.Host, expectedHost, StringComparison.OrdinalIgnoreCase))
            {
                return fetch with { Body = null, IsHtml = false };
            }

            current = next;
        }

        return FetchOutcome.Failed();
    }

    private bool IsAllowedScheme(Uri uri, bool isSeed)
    {
        if (string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (_options.AllowLoopback && IsLoopbackHost(uri.Host))
        {
            return true;
        }

        return !isSeed;
    }

    private async Task<FetchOutcome> FetchAsync(
        Uri uri,
        string expectedHost,
        SemaphoreSlim gate,
        CancellationToken cancellationToken,
        bool expectHome)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var timeoutSeconds = Math.Max(1, _options.RequestTimeoutSeconds);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.TryAddWithoutValidation("User-Agent", _options.UserAgent);

            using var response = await _httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                timeoutCts.Token);

            var status = (int)response.StatusCode;
            var contentType = response.Content.Headers.ContentType?.MediaType;
            Uri? redirect = null;
            if (response.Headers.Location is not null)
            {
                redirect = response.Headers.Location.IsAbsoluteUri
                    ? response.Headers.Location
                    : new Uri(uri, response.Headers.Location);
            }

            var isHtml = IsHtmlContentType(contentType);
            string? body = null;
            if (isHtml || IsAuxiliaryDocument(uri))
            {
                body = await ReadBodyAsync(response, timeoutCts.Token);
            }

            string? xRobotsTag = null;
            if (response.Headers.TryGetValues("X-Robots-Tag", out var robotsValues))
            {
                xRobotsTag = string.Join(", ", robotsValues);
            }

            return new FetchOutcome(
                Succeeded: true,
                FinalUri: uri,
                StatusCode: status,
                ContentType: contentType,
                Body: body,
                IsHtml: isHtml,
                RedirectLocation: redirect,
                XRobotsTag: xRobotsTag);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return FetchOutcome.Failed();
        }
        catch (OperationCanceledException)
        {
            return FetchOutcome.Failed();
        }
        catch (HttpRequestException)
        {
            return FetchOutcome.Failed();
        }
        catch (Exception)
        {
            return FetchOutcome.Failed();
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<string?> ReadBodyAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var max = Math.Max(1, _options.MaxBodyBytes);
        var buffer = new byte[Math.Min(8192, max)];
        using var collected = new MemoryStream(Math.Min(max, 8192));
        var remaining = max;
        while (remaining > 0)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(0, Math.Min(buffer.Length, remaining)), cancellationToken);
            if (read == 0)
            {
                break;
            }

            collected.Write(buffer, 0, read);
            remaining -= read;
        }

        return System.Text.Encoding.UTF8.GetString(collected.ToArray());
    }

    private void TryAddHtmlPage(
        FetchOutcome fetch,
        List<SiteCrawledPage> pages,
        List<SiteFinding> findings,
        string? robotsTxt)
    {
        if (fetch.FinalUri is null)
        {
            return;
        }

        if (!RobotsTxtParser.IsAllowed(robotsTxt, _options.UserAgent, fetch.FinalUri.AbsolutePath)
            && fetch.FinalUri.AbsolutePath is not "/" and not "")
        {
            AddFinding(
                findings,
                SiteIntelligenceErrors.RobotsDisallow.Code,
                SiteFindingSeverity.Medium,
                fetch.FinalUri.ToString(),
                "robots.txt proíbe o coletor nesta URL.",
                "Revisar o Disallow ou liberar o user-agent AdMetricsProSiteAudit se a URL deve ser auditada.");
            return;
        }

        if (fetch.StatusCode is >= 400 and <= 599)
        {
            AddFinding(
                findings,
                SiteIntelligenceErrors.HttpError.Code,
                fetch.StatusCode >= 500 ? SiteFindingSeverity.High : SiteFindingSeverity.Medium,
                fetch.FinalUri.ToString(),
                $"A URL devolveu HTTP {fetch.StatusCode}.",
                "Corrigir o status HTTP desta URL ou removê-la do sitemap.");
        }

        if (!fetch.IsHtml)
        {
            return;
        }

        if (pages.Count >= _options.MaxHtmlPages)
        {
            return;
        }

        pages.Add(new SiteCrawledPage(
            fetch.FinalUri.ToString(),
            fetch.StatusCode,
            fetch.ContentType,
            fetch.Body,
            fetch.IsHtml,
            fetch.XRobotsTag));
    }

    private static bool IsHtmlContentType(string? contentType) =>
        string.Equals(contentType, "text/html", StringComparison.OrdinalIgnoreCase)
        || string.Equals(contentType, "application/xhtml+xml", StringComparison.OrdinalIgnoreCase);

    private static bool IsAuxiliaryDocument(Uri uri)
    {
        var path = uri.AbsolutePath;
        return path.Equals("/robots.txt", StringComparison.OrdinalIgnoreCase)
            || path.Equals("/sitemap.xml", StringComparison.OrdinalIgnoreCase)
            || path.Equals("/llms.txt", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Baixa /llms.txt quando o robots.txt permite. 404 ou falha devolve nulo, sem achado HTTP.
    /// </summary>
    private async Task<string?> FetchLlmsTxtAsync(
        Uri llmsUri,
        string expectedHost,
        string? robotsTxt,
        SemaphoreSlim gate,
        CancellationToken cancellationToken)
    {
        if (!RobotsTxtParser.IsAllowed(robotsTxt, _options.UserAgent, "/llms.txt"))
        {
            return null;
        }

        var fetch = await FetchAsync(llmsUri, expectedHost, gate, cancellationToken, expectHome: false);
        if (!fetch.Succeeded || fetch.StatusCode is < 200 or >= 300)
        {
            return null;
        }

        return fetch.Body;
    }

    private static bool IsSameDocument(Uri left, Uri right) =>
        string.Equals(left.Host, right.Host, StringComparison.OrdinalIgnoreCase)
        && string.Equals(NormalizePath(left), NormalizePath(right), StringComparison.OrdinalIgnoreCase);

    private static string NormalizePath(Uri uri)
    {
        var path = uri.AbsolutePath;
        return string.IsNullOrEmpty(path) ? "/" : path.TrimEnd('/') is { Length: > 0 } trimmed ? trimmed : "/";
    }

    private static void AddFinding(
        List<SiteFinding> findings,
        string code,
        SiteFindingSeverity severity,
        string? url,
        string evidence,
        string recommendation)
    {
        var created = SiteFinding.Create(code, severity, url, evidence, recommendation);
        if (created.IsSuccess)
        {
            findings.Add(created.Value);
        }
    }

    private sealed record FetchOutcome(
        bool Succeeded,
        Uri? FinalUri,
        int StatusCode,
        string? ContentType,
        string? Body,
        bool IsHtml,
        Uri? RedirectLocation,
        string? XRobotsTag = null)
    {
        public static FetchOutcome Failed() => new(false, null, 0, null, null, false, null);
    }
}
