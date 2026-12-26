using System.Net;
using System.Text;
using FluentAssertions;
using Microsoft.Extensions.Options;
using SiteIntelligence.Application.Options;
using SiteIntelligence.Infrastructure.Seo;
using UnitTests.Backend.Common;

namespace UnitTests.Backend.SiteIntelligence.Infrastructure.Seo;

/// <summary>
/// Testes do adaptador PageSpeed com handler falso, sem internet.
/// </summary>
public sealed class PageSpeedClientTests
{
    private static readonly Uri Home = new("https://cliente.example/");

    /// <summary>
    /// Sem chave o cliente não chama a rede e devolve falha estável.
    /// </summary>
    [Fact]
    public async Task MeasureAsync_QuandoSemChave_NaoDeveChamarRede()
    {
        var called = false;
        var handler = new TestHttpMessageHandler((_, _) =>
        {
            called = true;
            return Json("{}");
        });

        var result = await CreateClient(handler, apiKey: "").MeasureAsync(Home, CancellationToken.None);

        called.Should().BeFalse();
        result.IsFailure.Should().BeTrue();
    }

    /// <summary>
    /// Com chave falsa o cliente mapeia LCP, INP e CLS do JSON.
    /// </summary>
    [Fact]
    public async Task MeasureAsync_QuandoProvedorDevolveMetricas_DeveMapear()
    {
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            request.RequestUri!.Query.Should().Contain("key=fake-key");
            request.RequestUri.Query.Should().Contain("strategy=mobile");
            return Json("""
                {
                  "loadingExperience": {
                    "metrics": {
                      "LARGEST_CONTENTFUL_PAINT_MS": { "percentile": 4200 },
                      "INTERACTION_TO_NEXT_PAINT": { "percentile": 610 },
                      "CUMULATIVE_LAYOUT_SHIFT_SCORE": { "percentile": 30 }
                    }
                  }
                }
                """);
        });

        var result = await CreateClient(handler, apiKey: "fake-key").MeasureAsync(Home, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.LcpMilliseconds.Should().Be(4200);
        result.Value.InpMilliseconds.Should().Be(610);
        result.Value.Cls.Should().Be(0.30);
    }

    /// <summary>
    /// HTTP 500 do provedor devolve falha, sem lançar.
    /// </summary>
    [Fact]
    public async Task MeasureAsync_QuandoProvedorFalha_DeveDevolverFalha()
    {
        var handler = new TestHttpMessageHandler((_, _) =>
            new HttpResponseMessage(HttpStatusCode.InternalServerError)
            {
                Content = new StringContent("erro", Encoding.UTF8, "text/plain"),
            });

        var result = await CreateClient(handler, apiKey: "fake-key").MeasureAsync(Home, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
    }

    private static HttpPageSpeedClient CreateClient(TestHttpMessageHandler handler, string apiKey) =>
        new(
            new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) },
            Options.Create(new PageSpeedOptions { ApiKey = apiKey }));

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
}
