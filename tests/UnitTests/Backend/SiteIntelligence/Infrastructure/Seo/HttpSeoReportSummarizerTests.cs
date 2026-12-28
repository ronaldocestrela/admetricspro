using System.Net;
using System.Text;
using FluentAssertions;
using Microsoft.Extensions.Options;
using SiteIntelligence.Application.Options;
using SiteIntelligence.Application.Seo;
using SiteIntelligence.Domain;
using SiteIntelligence.Infrastructure.Seo;
using UnitTests.Backend.Common;

namespace UnitTests.Backend.SiteIntelligence.Infrastructure.Seo;

/// <summary>
/// Testes do adaptador HTTP da síntese SEO com handler falso, sem internet (Subfase 3.1).
/// </summary>
public sealed class HttpSeoReportSummarizerTests
{
    private static readonly SeoReportSummaryRequest Request = new(
        [
            new SeoReportFindingSnapshot(
                "Seo.TitleMissing",
                "High",
                "https://cliente.example/",
                "A home não declara a tag title.",
                "Incluir um title único com até 60 caracteres."),
        ],
        "Consulta inicial",
        "BR",
        "Sao Paulo");

    /// <summary>
    /// Sem chave o adaptador não chama a rede e devolve falha estável.
    /// </summary>
    [Fact]
    public async Task SummarizeAsync_QuandoSemChave_NaoDeveChamarRede()
    {
        var called = false;
        var handler = new TestHttpMessageHandler((_, _) =>
        {
            called = true;
            return Json("{}");
        });

        var result = await CreateSummarizer(handler, apiKey: "").SummarizeAsync(Request, CancellationToken.None);

        called.Should().BeFalse();
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.SummaryUnavailable.Code);
    }

    /// <summary>
    /// Com chave falsa o adaptador mapeia o JSON e os tokens, sem enviar HTML nem a chave no corpo.
    /// </summary>
    [Fact]
    public async Task SummarizeAsync_QuandoProvedorDevolveJson_DeveMapearSemHtmlNemSegredo()
    {
        string? body = null;
        var handler = new TestHttpMessageHandler(async (request, _) =>
        {
            request.Headers.Authorization!.Scheme.Should().Be("Bearer");
            request.Headers.Authorization.Parameter.Should().Be("fake-key");
            body = await request.Content!.ReadAsStringAsync();
            return Json("""
                {
                  "choices": [
                    {
                      "message": {
                        "content": "{\"summary\":\"A home perde indexação por title ausente.\",\"actions\":[{\"findingCode\":\"Seo.TitleMissing\",\"effort\":\"Low\",\"impact\":\"High\"}]}"
                      }
                    }
                  ],
                  "usage": { "total_tokens": 144 }
                }
                """);
        });

        var result = await CreateSummarizer(handler, apiKey: "fake-key").SummarizeAsync(Request, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Summary.Should().Be("A home perde indexação por title ausente.");
        result.Value.Actions.Should().ContainSingle(action => action.FindingCode == "Seo.TitleMissing");
        result.Value.Actions[0].Effort.Should().Be("Low");
        result.Value.Actions[0].Impact.Should().Be("High");
        result.Value.LanguageTokens.Should().Be(144);
        body.Should().NotBeNull();
        body.Should().Contain("Seo.TitleMissing");
        body.Should().Contain("Consulta inicial");
        body.Should().Contain("Sao Paulo");
        body.Should().NotContain("<html");
        body.Should().NotContain("fake-key");
        body.Should().NotContain("ApiKey");
    }

    /// <summary>
    /// HTTP 500 do provedor devolve falha, sem lançar.
    /// </summary>
    [Fact]
    public async Task SummarizeAsync_QuandoProvedorFalha_DeveDevolverSummaryUnavailable()
    {
        var handler = new TestHttpMessageHandler((_, _) =>
            new HttpResponseMessage(HttpStatusCode.InternalServerError)
            {
                Content = new StringContent("erro", Encoding.UTF8, "text/plain"),
            });

        var result = await CreateSummarizer(handler, apiKey: "fake-key").SummarizeAsync(Request, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.SummaryUnavailable.Code);
    }

    /// <summary>
    /// JSON inválido no conteúdo do modelo devolve falha estável.
    /// </summary>
    [Fact]
    public async Task SummarizeAsync_QuandoJsonInvalido_DeveDevolverSummaryUnavailable()
    {
        var handler = new TestHttpMessageHandler((_, _) => Json("""
            {
              "choices": [ { "message": { "content": "isto nao e json" } } ]
            }
            """));

        var result = await CreateSummarizer(handler, apiKey: "fake-key").SummarizeAsync(Request, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.SummaryUnavailable.Code);
    }

    /// <summary>
    /// Timeout do cliente HTTP devolve falha estável, sem lançar.
    /// </summary>
    [Fact]
    public async Task SummarizeAsync_QuandoTimeout_DeveDevolverSummaryUnavailable()
    {
        var handler = new TestHttpMessageHandler(async (_, cancellationToken) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);
            return Json("{}");
        });
        var summarizer = new HttpSeoReportSummarizer(
            new HttpClient(handler)
            {
                BaseAddress = new Uri("https://siteai.example/v1/"),
                Timeout = TimeSpan.FromMilliseconds(50),
            },
            Options.Create(ConfiguredOptions("fake-key")));

        var result = await summarizer.SummarizeAsync(Request, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SiteIntelligenceErrors.SummaryUnavailable.Code);
    }

    private static HttpSeoReportSummarizer CreateSummarizer(TestHttpMessageHandler handler, string apiKey) =>
        new(
            new HttpClient(handler)
            {
                BaseAddress = new Uri("https://siteai.example/v1/"),
                Timeout = TimeSpan.FromSeconds(10),
            },
            Options.Create(ConfiguredOptions(apiKey)));

    private static SiteAiOptions ConfiguredOptions(string apiKey) =>
        new()
        {
            BaseUrl = "https://siteai.example/v1",
            Model = "gpt-4o-mini",
            ApiKey = apiKey,
            Temperature = 0.2,
            MaxTokens = 800,
            TimeoutSeconds = 30,
        };

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
}
