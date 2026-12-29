using System.Net;
using System.Net.Http.Headers;
using System.Text;
using FluentAssertions;
using Microsoft.Extensions.Options;
using SiteIntelligence.Application.Crawl;
using SiteIntelligence.Application.Options;
using SiteIntelligence.Domain;
using SiteIntelligence.Infrastructure.Crawl;
using UnitTests.Backend.Common;

namespace UnitTests.Backend.SiteIntelligence.Infrastructure;

/// <summary>
/// Testes do cliente de crawl com <see cref="TestHttpMessageHandler"/>, sem socket.
/// </summary>
public sealed class SiteCrawlerTests
{
    private static readonly Uri Seed = new("https://cliente.example/");

    /// <summary>
    /// Sitemap e redirect para outro host não são seguidos.
    /// </summary>
    [Fact]
    public async Task CrawlAsync_QuandoSitemapOuRedirectApontaOutroHost_DeveIgnorar()
    {
        var requested = new List<string>();
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            requested.Add(request.RequestUri!.ToString());
            var path = request.RequestUri.AbsolutePath;
            if (path == "/robots.txt")
            {
                return Text("User-agent: *\nDisallow:");
            }

            if (path == "/sitemap.xml")
            {
                return Xml("""
                    <urlset>
                      <url><loc>https://cliente.example/local</loc></url>
                      <url><loc>https://outro.example/fora</loc></url>
                    </urlset>
                    """);
            }

            if (path == "/local")
            {
                return Html("<html><body>local</body></html>");
            }

            if (path == "/")
            {
                var redirect = new HttpResponseMessage(HttpStatusCode.Redirect);
                redirect.Headers.Location = new Uri("https://outro.example/captura");
                return redirect;
            }

            return Html("<html><body>home</body></html>");
        });

        var result = await CreateCrawler(handler).CrawlAsync(Seed, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        requested.Should().OnlyContain(url => url.Contains("cliente.example", StringComparison.OrdinalIgnoreCase));
        requested.Should().NotContain(url => url.Contains("outro.example", StringComparison.OrdinalIgnoreCase));
        result.Value.Pages.Should().Contain(page => page.Url.Contains("/local", StringComparison.Ordinal));
        result.Value.Pages.Should().NotContain(page => page.Url.Contains("outro.example", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// O coletor para em 25 páginas HTML e marca o teto, sem falhar.
    /// </summary>
    [Fact]
    public async Task CrawlAsync_QuandoSitemapPassaDe25_DevePararEMarcarLimite()
    {
        var htmlGets = 0;
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == "/robots.txt")
            {
                return Text(string.Empty, HttpStatusCode.NotFound);
            }

            if (path == "/llms.txt")
            {
                return Text(string.Empty, HttpStatusCode.NotFound);
            }

            if (path == "/sitemap.xml")
            {
                var locs = string.Join(
                    "",
                    Enumerable.Range(1, 30).Select(i => $"<url><loc>https://cliente.example/p{i}</loc></url>"));
                return Xml($"<urlset>{locs}</urlset>");
            }

            htmlGets++;
            return Html($"<html><body>{path}</body></html>");
        });

        var result = await CreateCrawler(handler).CrawlAsync(Seed, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.PagesCrawled.Should().Be(25);
        result.Value.Pages.Should().HaveCount(25);
        result.Value.LimitReached.Should().BeTrue();
        htmlGets.Should().Be(25);
        result.Value.Findings.Should().Contain(finding => finding.Code == SiteIntelligenceErrors.CrawlLimitExceeded.Code);
    }

    /// <summary>
    /// Timeout da home vira Site.UrlUnreachable.
    /// </summary>
    [Fact]
    public async Task CrawlAsync_QuandoHomeEstouraTimeout_DeveRetornarUrlUnreachable()
    {
        var handler = new TestHttpMessageHandler(async (_, cancellationToken) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);
            return Html("<html></html>");
        });

        var options = DefaultOptions();
        options.RequestTimeoutSeconds = 1;
        var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(1) };
        var crawler = new HttpSiteCrawler(client, Options.Create(options));

        var result = await crawler.CrawlAsync(Seed, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.UrlUnreachable.Code);
    }

    /// <summary>
    /// Corpo acima do teto é truncado e a corrida segue.
    /// </summary>
    [Fact]
    public async Task CrawlAsync_QuandoCorpoPassaDoTeto_DeveTruncarESeguir()
    {
        var payload = new string('a', 80);
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path is "/robots.txt" or "/sitemap.xml")
            {
                return Text(string.Empty, HttpStatusCode.NotFound);
            }

            return Html($"<html><body>{payload}</body></html>");
        });

        var options = DefaultOptions();
        options.MaxBodyBytes = 32;
        var result = await CreateCrawler(handler, options).CrawlAsync(Seed, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var home = result.Value.Pages.Should().ContainSingle().Subject;
        home.Body.Should().NotBeNull();
        Encoding.UTF8.GetByteCount(home.Body!).Should().BeLessThanOrEqualTo(32);
    }

    /// <summary>
    /// Content-Type diferente de HTML é ignorado e não conta como página.
    /// </summary>
    [Fact]
    public async Task CrawlAsync_QuandoContentTypeNaoEHtml_DeveIgnorar()
    {
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == "/robots.txt")
            {
                return Text(string.Empty, HttpStatusCode.NotFound);
            }

            if (path == "/sitemap.xml")
            {
                return Xml("""
                    <urlset>
                      <url><loc>https://cliente.example/arquivo.pdf</loc></url>
                    </urlset>
                    """);
            }

            if (path == "/arquivo.pdf")
            {
                var pdf = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent("%PDF"u8.ToArray()),
                };
                pdf.Content.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
                return pdf;
            }

            return Html("<html><body>home</body></html>");
        });

        var result = await CreateCrawler(handler).CrawlAsync(Seed, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Pages.Should().ContainSingle(page => page.Url.Contains("cliente.example", StringComparison.Ordinal));
        result.Value.Pages.Should().NotContain(page => page.Url.Contains("arquivo.pdf", StringComparison.Ordinal));
        result.Value.PagesCrawled.Should().Be(1);
    }

    /// <summary>
    /// Disallow em robots.txt gera Site.RobotsDisallow e não baixa o HTML.
    /// </summary>
    [Fact]
    public async Task CrawlAsync_QuandoRobotsDisallow_DevePularHtmlEGerarAchado()
    {
        var requested = new List<string>();
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            requested.Add(request.RequestUri!.AbsolutePath);
            var path = request.RequestUri.AbsolutePath;
            if (path == "/robots.txt")
            {
                return Text("""
                    User-agent: AdMetricsProSiteAudit
                    Disallow: /secreto
                    """);
            }

            if (path == "/sitemap.xml")
            {
                return Xml("""
                    <urlset>
                      <url><loc>https://cliente.example/secreto</loc></url>
                      <url><loc>https://cliente.example/livre</loc></url>
                    </urlset>
                    """);
            }

            return Html($"<html><body>{path}</body></html>");
        });

        var result = await CreateCrawler(handler).CrawlAsync(Seed, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        requested.Should().NotContain("/secreto");
        result.Value.Findings.Should().Contain(finding =>
            finding.Code == SiteIntelligenceErrors.RobotsDisallow.Code
            && finding.Url != null
            && finding.Url.Contains("/secreto", StringComparison.Ordinal));
        result.Value.Pages.Should().Contain(page => page.Url.Contains("/livre", StringComparison.Ordinal));
    }

    /// <summary>
    /// Status 404 e 500 viram achado e o método não lança.
    /// </summary>
    [Fact]
    public async Task CrawlAsync_QuandoSitemapDevolve404E500_DeveGerarAchadoSemExcecao()
    {
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == "/robots.txt")
            {
                return Text(string.Empty, HttpStatusCode.NotFound);
            }

            if (path == "/sitemap.xml")
            {
                return Xml("""
                    <urlset>
                      <url><loc>https://cliente.example/sumiu</loc></url>
                      <url><loc>https://cliente.example/quebrou</loc></url>
                    </urlset>
                    """);
            }

            if (path == "/sumiu")
            {
                return Html("<html>missing</html>", HttpStatusCode.NotFound);
            }

            if (path == "/quebrou")
            {
                return Html("<html>error</html>", HttpStatusCode.InternalServerError);
            }

            return Html("<html><body>home</body></html>");
        });

        var act = async () => await CreateCrawler(handler).CrawlAsync(Seed, CancellationToken.None);

        var result = await act.Should().NotThrowAsync();
        result.Subject.IsSuccess.Should().BeTrue();
        result.Subject.Value.Findings.Should().Contain(finding =>
            finding.Code == SiteIntelligenceErrors.HttpError.Code
            && finding.Url != null
            && finding.Url.Contains("/sumiu", StringComparison.Ordinal));
        result.Subject.Value.Findings.Should().Contain(finding =>
            finding.Code == SiteIntelligenceErrors.HttpError.Code
            && finding.Url != null
            && finding.Url.Contains("/quebrou", StringComparison.Ordinal));
    }

    /// <summary>
    /// Host sem resposta vira Site.UrlUnreachable.
    /// </summary>
    [Fact]
    public async Task CrawlAsync_QuandoHostNaoResponde_DeveRetornarUrlUnreachable()
    {
        var handler = new TestHttpMessageHandler((_, _) =>
            Task.FromException<HttpResponseMessage>(new HttpRequestException("connection refused")));

        var result = await CreateCrawler(handler).CrawlAsync(Seed, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.UrlUnreachable.Code);
    }

    /// <summary>
    /// Todo request leva o User-Agent identificável do coletor.
    /// </summary>
    [Fact]
    public async Task CrawlAsync_DeveEnviarUserAgentAdMetricsProSiteAudit()
    {
        var agents = new List<string>();
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            agents.Add(request.Headers.UserAgent.ToString());
            var path = request.RequestUri!.AbsolutePath;
            if (path is "/robots.txt" or "/sitemap.xml")
            {
                return Text(string.Empty, HttpStatusCode.NotFound);
            }

            return Html("<html><body>home</body></html>");
        });

        var result = await CreateCrawler(handler).CrawlAsync(Seed, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        agents.Should().NotBeEmpty();
        agents.Should().OnlyContain(value => value.Contains("AdMetricsProSiteAudit", StringComparison.Ordinal));
    }

    /// <summary>
    /// A concorrência observada nunca passa de 2 requests.
    /// </summary>
    [Fact]
    public async Task CrawlAsync_QuandoHaVariasUrls_DeveLimitarConcorrenciaA2()
    {
        var inFlight = 0;
        var maxInFlight = 0;
        var gate = new object();
        var handler = new TestHttpMessageHandler(async (request, cancellationToken) =>
        {
            lock (gate)
            {
                inFlight++;
                if (inFlight > maxInFlight)
                {
                    maxInFlight = inFlight;
                }
            }

            try
            {
                await Task.Delay(40, cancellationToken);
                var path = request.RequestUri!.AbsolutePath;
                if (path == "/robots.txt")
                {
                    return Text(string.Empty, HttpStatusCode.NotFound);
                }

                if (path == "/sitemap.xml")
                {
                    var locs = string.Join(
                        "",
                        Enumerable.Range(1, 8).Select(i => $"<url><loc>https://cliente.example/p{i}</loc></url>"));
                    return Xml($"<urlset>{locs}</urlset>");
                }

                return Html($"<html><body>{path}</body></html>");
            }
            finally
            {
                lock (gate)
                {
                    inFlight--;
                }
            }
        });

        var result = await CreateCrawler(handler).CrawlAsync(Seed, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        maxInFlight.Should().BeLessThanOrEqualTo(2);
        maxInFlight.Should().BeGreaterThan(0);
    }

    /// <summary>
    /// Semente http falha validação; o dossiê já exige https.
    /// </summary>
    [Fact]
    public async Task CrawlAsync_QuandoSementeHttp_DeveRetornarSeedUrlInvalid()
    {
        var handler = new TestHttpMessageHandler((_, _) => Html("<html></html>"));

        var result = await CreateCrawler(handler).CrawlAsync(new Uri("http://cliente.example/"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.SeedUrlInvalid.Code);
    }

    /// <summary>
    /// Home 404 ainda é resposta do host: snapshot com achado, sem UrlUnreachable.
    /// </summary>
    [Fact]
    public async Task CrawlAsync_QuandoHome404_DeveDevolverSnapshotComAchado()
    {
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path is "/robots.txt" or "/sitemap.xml")
            {
                return Text(string.Empty, HttpStatusCode.NotFound);
            }

            return Html("<html>missing</html>", HttpStatusCode.NotFound);
        });

        var result = await CreateCrawler(handler).CrawlAsync(Seed, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.PagesCrawled.Should().BeGreaterThanOrEqualTo(1);
        result.Value.Findings.Should().Contain(finding => finding.Code == SiteIntelligenceErrors.HttpError.Code);
    }

    /// <summary>
    /// llms.txt com HTTP 2xx entra no snapshot e não conta como página HTML.
    /// </summary>
    [Fact]
    public async Task CrawlAsync_QuandoLlmsTxt200_DeveGravarCorpoSemContarPagina()
    {
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == "/robots.txt")
            {
                return Text("User-agent: *\nDisallow:");
            }

            if (path == "/sitemap.xml")
            {
                return Text(string.Empty, HttpStatusCode.NotFound);
            }

            if (path == "/llms.txt")
            {
                return Text("# Clinica\n> Oferta local.");
            }

            return Html("<html><body>home</body></html>");
        });

        var result = await CreateCrawler(handler).CrawlAsync(Seed, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.LlmsTxt.Should().Contain("Clinica");
        result.Value.PagesCrawled.Should().Be(1);
        result.Value.Pages.Should().NotContain(page => page.Url.Contains("llms.txt", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// llms.txt 404 deixa o campo nulo e não vira Site.HttpError.
    /// </summary>
    [Fact]
    public async Task CrawlAsync_QuandoLlmsTxt404_DeveDeixarNuloSemHttpError()
    {
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path is "/robots.txt" or "/sitemap.xml" or "/llms.txt")
            {
                return Text(string.Empty, HttpStatusCode.NotFound);
            }

            return Html("<html><body>home</body></html>");
        });

        var result = await CreateCrawler(handler).CrawlAsync(Seed, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.LlmsTxt.Should().BeNull();
        result.Value.Findings.Should().NotContain(finding =>
            finding.Code == SiteIntelligenceErrors.HttpError.Code
            && finding.Url != null
            && finding.Url.Contains("llms.txt", StringComparison.OrdinalIgnoreCase));
        result.Value.PagesCrawled.Should().Be(1);
    }

    /// <summary>
    /// robots.txt bloqueando /llms.txt impede o download do arquivo.
    /// </summary>
    [Fact]
    public async Task CrawlAsync_QuandoRobotsBloqueiaLlmsTxt_NaoDeveBaixarArquivo()
    {
        var requested = new List<string>();
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            requested.Add(request.RequestUri!.AbsolutePath);
            var path = request.RequestUri.AbsolutePath;
            if (path == "/robots.txt")
            {
                return Text("""
                    User-agent: AdMetricsProSiteAudit
                    Disallow: /llms.txt
                    """);
            }

            if (path is "/sitemap.xml")
            {
                return Text(string.Empty, HttpStatusCode.NotFound);
            }

            if (path == "/llms.txt")
            {
                return Text("# Nao deveria baixar");
            }

            return Html("<html><body>home</body></html>");
        });

        var result = await CreateCrawler(handler).CrawlAsync(Seed, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        requested.Should().NotContain("/llms.txt");
        result.Value.LlmsTxt.Should().BeNull();
        result.Value.PagesCrawled.Should().Be(1);
    }

    private static HttpSiteCrawler CreateCrawler(TestHttpMessageHandler handler, SiteCrawlOptions? options = null)
    {
        var resolved = options ?? DefaultOptions();
        var client = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(Math.Max(1, resolved.RequestTimeoutSeconds)),
        };
        return new HttpSiteCrawler(client, Options.Create(resolved));
    }

    private static SiteCrawlOptions DefaultOptions() => new()
    {
        EnforcePublicHosts = false,
        RequestTimeoutSeconds = 10,
        MaxHtmlPages = 25,
        MaxSitemapUrls = 25,
        MaxConcurrentRequests = 2,
        MaxBodyBytes = 1_048_576,
        MaxRedirects = 5,
        UserAgent = "AdMetricsProSiteAudit",
    };

    private static HttpResponseMessage Html(string body, HttpStatusCode status = HttpStatusCode.OK)
    {
        var response = new HttpResponseMessage(status)
        {
            Content = new StringContent(body, Encoding.UTF8, "text/html"),
        };
        return response;
    }

    private static HttpResponseMessage Text(string body, HttpStatusCode status = HttpStatusCode.OK)
    {
        return new HttpResponseMessage(status)
        {
            Content = new StringContent(body, Encoding.UTF8, "text/plain"),
        };
    }

    private static HttpResponseMessage Xml(string body)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/xml"),
        };
    }
}
