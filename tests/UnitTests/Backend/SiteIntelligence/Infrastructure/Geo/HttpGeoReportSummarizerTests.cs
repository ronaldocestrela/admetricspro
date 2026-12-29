using System.Net;
using System.Text;
using FluentAssertions;
using Microsoft.Extensions.Options;
using SiteIntelligence.Application.Geo;
using SiteIntelligence.Application.Options;
using SiteIntelligence.Application.Seo;
using SiteIntelligence.Domain;
using SiteIntelligence.Infrastructure.Geo;
using UnitTests.Backend.Common;

namespace UnitTests.Backend.SiteIntelligence.Infrastructure.Geo;

/// <summary>
/// Testes do adaptador HTTP da síntese GEO com handler falso, sem internet (Subfase 4.2).
/// </summary>
public sealed class HttpGeoReportSummarizerTests
{
    private static readonly GeoReportSummaryRequest Request = new(
        [
            new SeoReportFindingSnapshot(
                "Geo.LlmsTxtMissing",
                "Medium",
                "https://cliente.example/",
                "O arquivo llms.txt não foi encontrado na raiz do site.",
                "Publicar llms.txt na raiz descrevendo a marca e a oferta."),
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
            body = await request.Content!.ReadAsStringAsync();
            return Json("""
                {
                  "choices": [
                    {
                      "message": {
                        "content": "{\"summary\":\"O site ainda não publica llms.txt.\",\"actions\":[{\"findingCode\":\"Geo.LlmsTxtMissing\",\"effort\":\"Low\",\"impact\":\"High\"}]}"
                      }
                    }
                  ],
                  "usage": { "total_tokens": 88 }
                }
                """);
        });

        var result = await CreateSummarizer(handler, apiKey: "fake-key").SummarizeAsync(Request, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Summary.Should().Be("O site ainda não publica llms.txt.");
        result.Value.Actions.Should().ContainSingle(action => action.FindingCode == "Geo.LlmsTxtMissing");
        result.Value.LanguageTokens.Should().Be(88);
        body.Should().NotBeNull();
        body.Should().Contain("Geo.LlmsTxtMissing");
        body.Should().NotContain("<html");
        body.Should().NotContain("fake-key");
    }

    private static HttpGeoReportSummarizer CreateSummarizer(TestHttpMessageHandler handler, string apiKey) =>
        new(
            new HttpClient(handler)
            {
                BaseAddress = new Uri("https://siteai.example/v1/"),
                Timeout = TimeSpan.FromSeconds(10),
            },
            Options.Create(new SiteAiOptions
            {
                BaseUrl = "https://siteai.example/v1",
                Model = "gpt-4o-mini",
                ApiKey = apiKey,
                Temperature = 0.2,
                MaxTokens = 800,
                TimeoutSeconds = 30,
            }));

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
}
