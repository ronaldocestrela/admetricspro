using System.Net;
using System.Text;
using FluentAssertions;
using Microsoft.Extensions.Options;
using SiteIntelligence.Application.Options;
using SiteIntelligence.Infrastructure.Crawl;
using UnitTests.Backend.Common;

namespace UnitTests.Backend.SiteIntelligence.Infrastructure.Seo;

/// <summary>
/// O snapshot da coleta deve preservar o header X-Robots-Tag da página.
/// </summary>
public sealed class SiteCrawlerXRobotsTagTests
{
    /// <summary>
    /// Header X-Robots-Tag da home entra no snapshot.
    /// </summary>
    [Fact]
    public async Task CrawlAsync_QuandoHomeTemXRobotsTag_DeveGravarNoSnapshot()
    {
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path is "/robots.txt" or "/sitemap.xml")
            {
                return new HttpResponseMessage(HttpStatusCode.NotFound)
                {
                    Content = new StringContent(string.Empty, Encoding.UTF8, "text/plain"),
                };
            }

            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("<html><body>home</body></html>", Encoding.UTF8, "text/html"),
            };
            response.Headers.TryAddWithoutValidation("X-Robots-Tag", "noindex, nofollow");
            return response;
        });

        var crawler = new HttpSiteCrawler(
            new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) },
            Options.Create(new SiteCrawlOptions { EnforcePublicHosts = false }));

        var result = await crawler.CrawlAsync(new Uri("https://cliente.example/"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Pages.Should().ContainSingle();
        result.Value.Pages[0].XRobotsTag.Should().Be("noindex, nofollow");
    }
}
