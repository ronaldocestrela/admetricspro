using System.Net;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Options;
using SocialPublishing.Application.Ideation;
using SocialPublishing.Application.Options;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Ideation;
using SocialPublishing.Infrastructure.Ai;
using UnitTests.Backend.Common;
using Xunit;

namespace UnitTests.Backend.SocialPublishing.Infrastructure;

/// <summary>
/// Testes do adaptador HTTP do agente de ideação.
/// </summary>
public sealed class HttpSocialIdeationAgentTests
{
    private const string ApiKey = "sk-test-key";

    /// <summary>
    /// JSON válido deve devolver o payload e os tokens.
    /// </summary>
    [Fact]
    public async Task ProposeAsync_ComJsonValido_DeveRetornarPayload()
    {
        var handler = new TestHttpMessageHandler((_, _) => SuccessChatResponse("""{"ideas":[{"hook":"Gancho"}]}"""));
        var agent = CreateAgent(handler);

        var result = await agent.ProposeAsync(SampleDossier(), null, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.PayloadJson.Should().Contain("ideas");
        result.Value.LanguageTokens.Should().BeGreaterThan(0);
    }

    /// <summary>
    /// Configuração ausente retorna AiConfigurationMissing.
    /// </summary>
    [Fact]
    public async Task ProposeAsync_SemConfiguracao_RetornaAiConfigurationMissing()
    {
        var handler = new TestHttpMessageHandler((_, _) => SuccessChatResponse("{}"));
        var agent = CreateAgent(handler, apiKey: string.Empty);

        var result = await agent.ProposeAsync(SampleDossier(), null, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.AiConfigurationMissing.Code);
    }

    /// <summary>
    /// HTTP 500 retorna IdeaPackInvalid.
    /// </summary>
    [Fact]
    public async Task ProposeAsync_ComHttp500_RetornaIdeaPackInvalid()
    {
        var handler = new TestHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var agent = CreateAgent(handler);

        var result = await agent.ProposeAsync(SampleDossier(), null, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(SocialErrors.IdeaPackInvalid.Code);
    }

    /// <summary>
    /// O prompt não deve incluir token nem HTML.
    /// </summary>
    [Fact]
    public async Task ProposeAsync_DeveEnviarPromptSemSegredo()
    {
        string? body = null;
        var handler = new TestHttpMessageHandler(async (request, _) =>
        {
            body = await request.Content!.ReadAsStringAsync();
            return SuccessChatResponse("""{"ideas":[]}""");
        });
        var agent = CreateAgent(handler);

        await agent.ProposeAsync(SampleDossier(), "Social.IdeaPackInvalid: recusado", CancellationToken.None);

        body.Should().NotBeNull();
        body.Should().NotContain(ApiKey);
        body.Should().NotContain("<html");
        body.Should().Contain("Social.IdeaPackInvalid");
        body.Should().Contain("ideation-model");
    }

    private static HttpSocialIdeationAgent CreateAgent(
        TestHttpMessageHandler handler,
        string apiKey = ApiKey,
        string baseUrl = "https://llm.example/v1/")
    {
        var client = new HttpClient(handler) { BaseAddress = new Uri(baseUrl) };
        var options = Options.Create(new SocialAiOptions
        {
            ApiKey = apiKey,
            BaseUrl = baseUrl,
            Model = "gpt-test",
            IdeationModel = "ideation-model",
            Temperature = 0.2,
            MaxTokens = 800,
            IdeationMaxTokens = 2000,
            TimeoutSeconds = 30,
        });
        return new HttpSocialIdeationAgent(client, options);
    }

    private static HttpResponseMessage SuccessChatResponse(string innerJson)
    {
        var payload = JsonSerializer.Serialize(new
        {
            choices = new[]
            {
                new { message = new { content = innerJson } },
            },
            usage = new { total_tokens = 42 },
        });

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json"),
        };
    }

    private static SocialIdeationDossier SampleDossier()
    {
        var brand = BrandVoiceProfile.Create(
            Guid.NewGuid(),
            "Tom",
            "Persona",
            ["https://example.com"],
            [],
            EmojiPolicy.Allowed,
            15,
            40,
            20,
            25,
            15).Value;

        return new SocialIdeationDossier(
            Guid.NewGuid(),
            brand,
            [],
            new DateOnly(2026, 11, 2),
            new DateOnly(2026, 11, 6),
            "America/Sao_Paulo",
            5,
            [OrganicPlatform.Instagram],
            Guid.NewGuid(),
            StrategyCitationKeys.FromPlanCounts(1, 0, 0),
            "Oferta",
            "ICP",
            "Posicionamento",
            ["Acao 30"],
            [],
            [],
            "Atrair",
            "Capturar",
            "Converter",
            []);
    }
}
