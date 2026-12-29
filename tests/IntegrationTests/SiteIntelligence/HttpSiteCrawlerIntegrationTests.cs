using System.Net;
using System.Net.Sockets;
using System.Text;
using FluentAssertions;
using Microsoft.Extensions.Options;
using SiteIntelligence.Application.Options;
using SiteIntelligence.Infrastructure.Crawl;

namespace IntegrationTests.SiteIntelligence;

/// <summary>
/// Crawl contra servidor HTTP local em loopback. Sem internet.
/// </summary>
public sealed class HttpSiteCrawlerIntegrationTests
{
    /// <summary>
    /// Coleta home, robots e sitemap no listener local e devolve o HTML da home.
    /// </summary>
    [Fact]
    public async Task CrawlAsync_ComServidorLocal_DeveColetarHomeRobotsESitemap()
    {
        var port = ReserveLoopbackPort();
        var prefix = $"http://127.0.0.1:{port}/";
        using var listener = new HttpListener();
        listener.Prefixes.Add(prefix);
        listener.Start();

        var serve = Task.Run(() => ServeSiteAsync(listener));

        try
        {
            using var handler = new HttpClientHandler { AllowAutoRedirect = false };
            using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) };
            var options = Options.Create(new SiteCrawlOptions
            {
                AllowLoopback = true,
                EnforcePublicHosts = true,
                RequestTimeoutSeconds = 10,
                UserAgent = "AdMetricsProSiteAudit",
            });
            var crawler = new HttpSiteCrawler(client, options);

            var result = await crawler.CrawlAsync(new Uri(prefix), CancellationToken.None);

            result.IsSuccess.Should().BeTrue();
            result.Value.PagesCrawled.Should().BeGreaterThanOrEqualTo(1);
            result.Value.Pages.Should().Contain(page => page.Body != null && page.Body.Contains("oferta-local", StringComparison.Ordinal));
            result.Value.RobotsTxt.Should().Contain("AdMetricsProSiteAudit");
            result.Value.SitemapXml.Should().Contain("/sobre");
            result.Value.Pages.Should().Contain(page => page.Url.Contains("/sobre", StringComparison.Ordinal));
        }
        finally
        {
            listener.Stop();
            await serve;
        }
    }

    private static int ReserveLoopbackPort()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }

    private static async Task ServeSiteAsync(HttpListener listener)
    {
        while (listener.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await listener.GetContextAsync();
            }
            catch (HttpListenerException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }

            var path = context.Request.Url?.AbsolutePath ?? "/";
            var (status, contentType, body) = path switch
            {
                "/robots.txt" => (200, "text/plain", "User-agent: AdMetricsProSiteAudit\nDisallow:\n"),
                "/llms.txt" => (404, "text/plain", string.Empty),
                "/sitemap.xml" => (200, "application/xml",
                    """
                    <?xml version="1.0" encoding="UTF-8"?>
                    <urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
                      <url><loc>http://127.0.0.1:{PORT}/sobre</loc></url>
                    </urlset>
                    """.Replace("{PORT}", context.Request.Url!.Port.ToString(), StringComparison.Ordinal)),
                "/sobre" => (200, "text/html", "<html><body>sobre-local</body></html>"),
                _ => (200, "text/html", "<html><body>oferta-local</body></html>"),
            };

            var buffer = Encoding.UTF8.GetBytes(body);
            context.Response.StatusCode = status;
            context.Response.ContentType = contentType;
            context.Response.ContentLength64 = buffer.Length;
            await context.Response.OutputStream.WriteAsync(buffer);
            context.Response.Close();
        }
    }
}
