using System.Net;
using System.Text;
using System.Text.Json;
using Agents.Application.Strategy;
using Agents.Domain;
using Agents.Domain.Dossiers;
using Agents.Infrastructure.Strategy;
using FluentAssertions;
using Microsoft.Extensions.Options;
using UnitTests.Backend.Agents.Application;
using UnitTests.Backend.Common;

namespace UnitTests.Backend.Agents.Infrastructure;

/// <summary>
/// Testes do adaptador HTTP do estrategista com handler falso, sem internet (subfase 5.3).
/// </summary>
public sealed class HttpDigitalStrategistAgentTests
{
    /// <summary>
    /// Sem chave o adaptador não chama a rede e devolve falha estável.
    /// </summary>
    [Fact]
    public async Task GenerateAsync_WhenApiKeyMissing_ShouldNotCallNetwork()
    {
        var called = false;
        var handler = new TestHttpMessageHandler((_, _) =>
        {
            called = true;
            return Json("{}");
        });

        var result = await CreateAgent(handler, apiKey: "").GenerateAsync(SamplePackage(), correctionHint: null, CancellationToken.None);

        called.Should().BeFalse();
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(StrategyErrors.ProviderUnavailable.Code);
    }

    /// <summary>
    /// Com chave falsa o adaptador devolve o JSON do contrato, temperatura baixa e response_format JSON.
    /// </summary>
    [Fact]
    public async Task GenerateAsync_WhenProviderReturnsJson_ShouldMapPayloadAndTokens()
    {
        string? body = null;
        var handler = new TestHttpMessageHandler(async (request, _) =>
        {
            request.Headers.Authorization!.Scheme.Should().Be("Bearer");
            request.Headers.Authorization.Parameter.Should().Be("fake-key");
            body = await request.Content!.ReadAsStringAsync();
            var envelope = JsonSerializer.Serialize(new
            {
                choices = new[] { new { message = new { content = DigitalStrategyDocumentTests.ValidJson() } } },
                usage = new { total_tokens = 2100 },
            });
            return Json(envelope);
        });

        var result = await CreateAgent(handler, apiKey: "fake-key").GenerateAsync(SamplePackage(), null, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.PayloadJson.Should().Contain("agents.strategy.v1");
        result.Value.LanguageTokens.Should().Be(2100);
        body.Should().Contain("\"temperature\":0.2");
        body.Should().Contain("json_object");
        body.Should().Contain("strategy-model");
        body.Should().NotContain("fake-key");
        body.Should().NotContain("<html");
    }

    /// <summary>
    /// HTTP 429 vira falha transitória.
    /// </summary>
    [Fact]
    public async Task GenerateAsync_WhenProviderReturns429_ShouldBeTransient()
    {
        var handler = new TestHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.TooManyRequests));

        var result = await CreateAgent(handler, apiKey: "fake-key").GenerateAsync(SamplePackage(), null, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().BeAssignableTo<BuildingBlocks.Domain.Primitives.ITransientIntegrationFailure>();
    }

    private static HttpDigitalStrategistAgent CreateAgent(TestHttpMessageHandler handler, string apiKey) =>
        new(
            new HttpClient(handler)
            {
                BaseAddress = new Uri("https://siteai.example/v1/"),
                Timeout = TimeSpan.FromSeconds(10),
            },
            Options.Create(new StrategistAiOptions
            {
                BaseUrl = "https://siteai.example/v1",
                Model = "strategy-model",
                ApiKey = apiKey,
                Temperature = 0.2,
                MaxTokens = 4000,
                TimeoutSeconds = 30,
            }));

    private static StrategyInputPackage SamplePackage() =>
        new(
            new StrategyDossierSlice(
                Guid.NewGuid(),
                Guid.NewGuid(),
                1,
                "https://cliente.example/oferta",
                "Consultoria de tráfego pago",
                "Agências de médio porte no Brasil",
                5000m,
                [AcquisitionChannel.OrganicInstagram, AcquisitionChannel.MetaAds],
                "Brasil",
                "São Paulo",
                ["garantido"],
                [],
                []),
            BrandVoice: null,
            Seo: null,
            Geo: null,
            new StrategyConnectionsSlice(false, false, []),
            new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 28, 0, 0, 0, DateTimeKind.Utc),
            PaidMetrics: null,
            SocialMetrics: null,
            [StrategyGapCodes.BrandVoice, StrategyGapCodes.SeoReport, StrategyGapCodes.GeoReport, StrategyGapCodes.PaidMetrics, StrategyGapCodes.SocialMetrics]);

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
}
