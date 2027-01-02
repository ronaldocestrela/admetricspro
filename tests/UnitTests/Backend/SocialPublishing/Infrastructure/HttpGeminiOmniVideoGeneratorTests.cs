using System.Net;
using System.Text;
using FluentAssertions;
using Microsoft.Extensions.Options;
using SocialPublishing.Application.Options;
using SocialPublishing.Application.Planning.Videos;
using SocialPublishing.Domain;
using SocialPublishing.Domain.Brand;
using SocialPublishing.Domain.Connections;
using SocialPublishing.Domain.Posts;
using SocialPublishing.Infrastructure.Ai;
using UnitTests.Backend.Common;
using Xunit;

namespace UnitTests.Backend.SocialPublishing.Infrastructure;

/// <summary>
/// Testes do adaptador HTTP <see cref="HttpGeminiOmniVideoGenerator"/>.
/// </summary>
public sealed class HttpGeminiOmniVideoGeneratorTests
{
    private const string ApiKey = "gemini-video-test-key";

    private static readonly byte[] MinimalMp4 = "fake-mp4-bytes"u8.ToArray();

    /// <summary>
    /// Resposta inline com vídeo deve devolver bytes MP4 e enviar 9:16 / 15s.
    /// </summary>
    [Fact]
    public async Task GenerateAsync_ComVideoInline_DeveRetornarMp4EEnviar916()
    {
        string? body = null;
        var handler = new TestHttpMessageHandler(async (request, _) =>
        {
            body = request.Content is null ? null : await request.Content.ReadAsStringAsync();
            return SuccessInlineResponse(MinimalMp4);
        });
        var generator = CreateGenerator(handler);

        var result = await generator.GenerateAsync(SampleBrief(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Content.Should().Equal(MinimalMp4);
        result.Value.MimeType.Should().Be(OrganicMediaMimeTypes.Mp4);
        body.Should().Contain("9:16");
        body.Should().Contain("15s");
        body.Should().Contain("gemini-omni-1.2-flash");
    }

    /// <summary>
    /// Entrega por URI faz poll até ACTIVE e baixa os bytes.
    /// </summary>
    [Fact]
    public async Task GenerateAsync_ComDeliveryUri_DeveBaixarArquivoAtivo()
    {
        var handler = new TestHttpMessageHandler((request, _) =>
        {
            var path = request.RequestUri?.PathAndQuery ?? string.Empty;
            if (request.Method == HttpMethod.Post)
            {
                return Task.FromResult(SuccessUriResponse("files/video-1"));
            }

            if (path.Contains("files/video-1", StringComparison.Ordinal) && !path.Contains("alt=media", StringComparison.Ordinal))
            {
                return Task.FromResult(JsonResponse("""{"name":"files/video-1","state":"ACTIVE"}"""));
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(MinimalMp4),
            });
        });
        var generator = CreateGenerator(handler);

        var result = await generator.GenerateAsync(SampleBrief(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Content.Should().Equal(MinimalMp4);
    }

    /// <summary>
    /// Configuração incompleta devolve VideoAiConfigurationMissing.
    /// </summary>
    [Fact]
    public async Task GenerateAsync_SemApiKey_DeveRetornarVideoAiConfigurationMissing()
    {
        var handler = new TestHttpMessageHandler((_, _) => SuccessInlineResponse(MinimalMp4));
        var generator = CreateGenerator(handler, apiKey: string.Empty);

        var result = await generator.GenerateAsync(SampleBrief(), CancellationToken.None);

        result.Error.Code.Should().Be(SocialErrors.VideoAiConfigurationMissing.Code);
    }

    /// <summary>
    /// HTTP 429 é falha transitória.
    /// </summary>
    [Fact]
    public async Task GenerateAsync_ComHttp429_DeveRetornarFalhaTransitoria()
    {
        var handler = new TestHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.TooManyRequests));
        var generator = CreateGenerator(handler);

        var result = await generator.GenerateAsync(SampleBrief(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().BeAssignableTo<BuildingBlocks.Domain.Primitives.ITransientIntegrationFailure>();
    }

    /// <summary>
    /// HTTP 500 é falha transitória.
    /// </summary>
    [Fact]
    public async Task GenerateAsync_ComHttp500_DeveRetornarFalhaTransitoria()
    {
        var handler = new TestHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var generator = CreateGenerator(handler);

        var result = await generator.GenerateAsync(SampleBrief(), CancellationToken.None);

        result.Error.Should().BeAssignableTo<BuildingBlocks.Domain.Primitives.ITransientIntegrationFailure>();
    }

    /// <summary>
    /// HTTP 400 devolve VideoGenerationFailed.
    /// </summary>
    [Fact]
    public async Task GenerateAsync_ComHttp400_DeveRetornarVideoGenerationFailed()
    {
        var handler = new TestHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.BadRequest));
        var generator = CreateGenerator(handler);

        var result = await generator.GenerateAsync(SampleBrief(), CancellationToken.None);

        result.Error.Code.Should().Be(SocialErrors.VideoGenerationFailed.Code);
    }

    private static HttpGeminiOmniVideoGenerator CreateGenerator(TestHttpMessageHandler handler, string apiKey = ApiKey)
    {
        var client = new HttpClient(handler) { BaseAddress = new Uri("https://generativelanguage.googleapis.com/") };
        return new HttpGeminiOmniVideoGenerator(
            client,
            Options.Create(new SocialVideoAiOptions
            {
                BaseUrl = "https://generativelanguage.googleapis.com",
                Model = "gemini-omni-1.2-flash",
                ApiKey = apiKey,
                Resolution = "1080p",
                TimeoutSeconds = 30,
            }));
    }

    private static VideoBrief SampleBrief() =>
        new(
            "Corpo",
            ContentPillar.Authority,
            OrganicPlatform.Instagram,
            OrganicPostFormat.Reel,
            "Persona",
            "Tom",
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            "9:16",
            15,
            "Gancho",
            "CTA",
            ["Cena"],
            null,
            null);

    private static HttpResponseMessage SuccessInlineResponse(byte[] content)
    {
        var base64 = Convert.ToBase64String(content);
        var json = "{\"status\":\"completed\",\"steps\":[{\"type\":\"model_output\",\"content\":[{\"type\":\"video\",\"mime_type\":\"video/mp4\",\"data\":\""
            + base64
            + "\"}]}]}";
        return JsonResponse(json);
    }

    private static HttpResponseMessage SuccessUriResponse(string fileName)
    {
        var json = "{\"status\":\"completed\",\"steps\":[{\"type\":\"model_output\",\"content\":[{\"type\":\"video\",\"mime_type\":\"video/mp4\",\"uri\":\"https://generativelanguage.googleapis.com/v1beta/"
            + fileName
            + "\"}]}]}";
        return JsonResponse(json);
    }

    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
}
